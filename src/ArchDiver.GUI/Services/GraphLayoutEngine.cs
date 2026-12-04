using System;
using System.Collections.Generic;
using System.Linq;
using ArchDiver.GUI.ViewModels;
using ArchDiver.Shared.Models;

namespace ArchDiver.GUI.Services;

public static class GraphLayoutEngine
{
    public static void ApplyCircularLayout(IReadOnlyList<NodeViewModel> nodes, double centerX, double centerY, double radius = 240)
    {
        if (nodes.Count == 0) return;

        // Group by components and classes for layered circular layout
        var components = nodes.Where(n => n.Type == NodeType.Component).ToList();
        var classes = nodes.Where(n => n.Type == NodeType.Class).ToList();

        if (components.Count > 0 && classes.Count > 0)
        {
            // Outer ring: Components
            double compRadius = radius;
            for (int i = 0; i < components.Count; i++)
            {
                double angle = (2 * Math.PI * i) / components.Count - Math.PI / 2;
                components[i].X = centerX + compRadius * Math.Cos(angle);
                components[i].Y = centerY + compRadius * Math.Sin(angle);
            }

            // Inner ring: Classes
            double classRadius = radius * 0.58;
            for (int i = 0; i < classes.Count; i++)
            {
                double angle = (2 * Math.PI * i) / classes.Count - Math.PI / 2;
                classes[i].X = centerX + classRadius * Math.Cos(angle);
                classes[i].Y = centerY + classRadius * Math.Sin(angle);
            }
        }
        else
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                double angle = (2 * Math.PI * i) / nodes.Count - Math.PI / 2;
                nodes[i].X = centerX + radius * Math.Cos(angle);
                nodes[i].Y = centerY + radius * Math.Sin(angle);
            }
        }
    }

    public static void ApplyForceDirectedLayout(
        IReadOnlyList<NodeViewModel> nodes,
        IReadOnlyList<EdgeViewModel> edges,
        double centerX,
        double centerY,
        int iterations = 90)
    {
        if (nodes.Count == 0) return;

        int count = nodes.Count;
        double area = 650.0 * 650.0;
        double k = Math.Sqrt(area / count); // Optimal distance
        double temperature = 150.0;
        double cooling = temperature / (iterations + 1);

        // Work on local position buffers to avoid firing PropertyChanged per iteration
        double[] posX = new double[count];
        double[] posY = new double[count];
        double[] dx = new double[count];
        double[] dy = new double[count];

        var indexMap = new Dictionary<NodeViewModel, int>(count);
        for (int i = 0; i < count; i++)
        {
            posX[i] = nodes[i].X;
            posY[i] = nodes[i].Y;
            indexMap[nodes[i]] = i;
        }

        // Pre-resolve edge index pairs once outside the simulation loop
        var edgePairs = new List<(int Src, int Tgt)>(edges.Count);
        foreach (var edge in edges)
        {
            if (indexMap.TryGetValue(edge.Source, out int srcIdx) &&
                indexMap.TryGetValue(edge.Target, out int tgtIdx))
            {
                edgePairs.Add((srcIdx, tgtIdx));
            }
        }

        for (int iter = 0; iter < iterations; iter++)
        {
            Array.Clear(dx, 0, count);
            Array.Clear(dy, 0, count);

            // 1. Repulsive forces between every pair of nodes
            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    double deltaX = posX[i] - posX[j];
                    double deltaY = posY[i] - posY[j];
                    double dist = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
                    if (dist < 0.01)
                    {
                        deltaX = (Random.Shared.NextDouble() - 0.5) * 2;
                        deltaY = (Random.Shared.NextDouble() - 0.5) * 2;
                        dist = 1.0;
                    }

                    // Repulsion: f_r = (k * k) / dist
                    double force = (k * k) / dist;
                    double fx = (deltaX / dist) * force;
                    double fy = (deltaY / dist) * force;

                    dx[i] += fx;
                    dy[i] += fy;
                    dx[j] -= fx;
                    dy[j] -= fy;
                }
            }

            // 2. Attractive forces along edges
            foreach (var (srcIdx, tgtIdx) in edgePairs)
            {
                double deltaX = posX[srcIdx] - posX[tgtIdx];
                double deltaY = posY[srcIdx] - posY[tgtIdx];
                double dist = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
                if (dist < 0.01) continue;

                // Attraction: f_a = (dist * dist) / k
                double force = (dist * dist) / k;
                double fx = (deltaX / dist) * force;
                double fy = (deltaY / dist) * force;

                dx[srcIdx] -= fx;
                dy[srcIdx] -= fy;
                dx[tgtIdx] += fx;
                dy[tgtIdx] += fy;
            }

            // 3. Gravitational pull toward center
            for (int i = 0; i < count; i++)
            {
                double deltaX = centerX - posX[i];
                double deltaY = centerY - posY[i];
                double dist = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
                if (dist > 1.0)
                {
                    dx[i] += deltaX * 0.03;
                    dy[i] += deltaY * 0.03;
                }
            }

            // 4. Update positions capped by current temperature
            for (int i = 0; i < count; i++)
            {
                double disp = Math.Sqrt(dx[i] * dx[i] + dy[i] * dy[i]);
                if (disp > 0.01)
                {
                    double limited = Math.Min(disp, temperature);
                    posX[i] += (dx[i] / disp) * limited;
                    posY[i] += (dy[i] / disp) * limited;
                }
            }

            temperature = Math.Max(0.1, temperature - cooling);
        }

        // Write back final coordinates once
        for (int i = 0; i < count; i++)
        {
            nodes[i].X = posX[i];
            nodes[i].Y = posY[i];
        }
    }
}
