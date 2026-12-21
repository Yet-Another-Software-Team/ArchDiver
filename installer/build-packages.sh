#!/usr/bin/env bash
set -euo pipefail

VERSION="0.1.0"
RID=""
OUTPUT_DIR="artifacts/dist"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --version) VERSION="$2"; shift 2 ;;
    --rid) RID="$2"; shift 2 ;;
    --output) OUTPUT_DIR="$2"; shift 2 ;;
    -h|--help)
      echo "Usage: $0 [--version 0.1.0] [--rid linux-x64|linux-arm64|osx-arm64|osx-x64] [--output artifacts/dist]"
      exit 0
      ;;
    *) echo "Unknown argument: $1" >&2; exit 1 ;;
  esac
done

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
CLEAN_VERSION="${VERSION#v}"
CLEAN_VERSION="${CLEAN_VERSION#V}"

if [[ -z "$RID" ]]; then
  OS="$(uname -s)"
  ARCH="$(uname -m)"
  case "$OS" in
    Linux)  OS_PART="linux" ;;
    Darwin) OS_PART="osx" ;;
    *) echo "Unsupported OS: $OS" >&2; exit 1 ;;
  esac
  case "$ARCH" in
    x86_64|amd64) ARCH_PART="x64" ;;
    arm64|aarch64) ARCH_PART="arm64" ;;
    *) echo "Unsupported architecture: $ARCH" >&2; exit 1 ;;
  esac
  RID="${OS_PART}-${ARCH_PART}"
fi

STAGE_ROOT="$REPO_ROOT/artifacts/stage/$RID"
CLI_RAW="$STAGE_ROOT/cli-raw"
GUI_RAW="$STAGE_ROOT/gui-raw"
BUNDLE_DIR="$STAGE_ROOT/bundle"

if [[ "$OUTPUT_DIR" = /* ]]; then
  DIST_DIR="$OUTPUT_DIR"
else
  DIST_DIR="$REPO_ROOT/$OUTPUT_DIR"
fi

rm -rf "$STAGE_ROOT"
mkdir -p "$CLI_RAW" "$GUI_RAW" "$BUNDLE_DIR" "$DIST_DIR"

strip_non_runtime() {
  find "$1" -type f \( -name '*.pdb' -o -name '*.lib' -o -name '*.a' -o -name '*.xml' -o -name '*.exp' \) -delete
}

echo "==> Publishing ArchDiver CLI ($RID, v$CLEAN_VERSION)..."
dotnet publish "$REPO_ROOT/src/ArchDiver.Cli/ArchDiver.Cli.csproj" \
  -c Release \
  -r "$RID" \
  --self-contained true \
  -p:Version="$CLEAN_VERSION" \
  -p:PublishSingleFile=false \
  -p:DebugType=None \
  -p:DebugSymbols=false \
  -o "$CLI_RAW"
strip_non_runtime "$CLI_RAW"
chmod +x "$CLI_RAW/archdiver"

echo "==> Publishing ArchDiver GUI ($RID, v$CLEAN_VERSION)..."
dotnet publish "$REPO_ROOT/src/ArchDiver.GUI/ArchDiver.GUI.csproj" \
  -c Release \
  -r "$RID" \
  --self-contained true \
  -p:Version="$CLEAN_VERSION" \
  -p:PublishSingleFile=false \
  -p:DebugType=None \
  -p:DebugSymbols=false \
  -o "$GUI_RAW"
strip_non_runtime "$GUI_RAW"
chmod +x "$GUI_RAW/ArchDiver.GUI"

echo "==> Staging combined GUI+CLI bundle..."
cp -a "$GUI_RAW/." "$BUNDLE_DIR/"
cp -an "$CLI_RAW/." "$BUNDLE_DIR/" 2>/dev/null || cp -a "$CLI_RAW/." "$BUNDLE_DIR/"
# Ensure GUI-specific entry files remain intact
cp -a "$GUI_RAW/ArchDiver.GUI"* "$BUNDLE_DIR/"
chmod +x "$BUNDLE_DIR/archdiver" "$BUNDLE_DIR/ArchDiver.GUI"

echo "==> Creating tar.gz archives..."
CLI_TAR="$DIST_DIR/archdiver-cli-${CLEAN_VERSION}-${RID}.tar.gz"
GUI_TAR="$DIST_DIR/archdiver-gui-${CLEAN_VERSION}-${RID}.tar.gz"
BUNDLE_TAR="$DIST_DIR/archdiver-bundle-${CLEAN_VERSION}-${RID}.tar.gz"

tar -C "$CLI_RAW" -czf "$CLI_TAR" .
tar -C "$GUI_RAW" -czf "$GUI_TAR" .
tar -C "$BUNDLE_DIR" -czf "$BUNDLE_TAR" .

PRODUCED=("$CLI_TAR" "$GUI_TAR" "$BUNDLE_TAR")

# Linux .deb package
if [[ "$RID" == linux-* ]] && command -v dpkg-deb >/dev/null 2>&1; then
  echo "==> Building Debian package (.deb)..."
  DEB_ARCH="amd64"
  [[ "$RID" == "linux-arm64" ]] && DEB_ARCH="arm64"

  DEB_ROOT="$STAGE_ROOT/deb-pkg"
  mkdir -p \
    "$DEB_ROOT/DEBIAN" \
    "$DEB_ROOT/opt/archdiver" \
    "$DEB_ROOT/usr/bin" \
    "$DEB_ROOT/usr/share/applications" \
    "$DEB_ROOT/usr/share/icons/hicolor/512x512/apps"

  cp -a "$BUNDLE_DIR/." "$DEB_ROOT/opt/archdiver/"
  ln -s "/opt/archdiver/archdiver" "$DEB_ROOT/usr/bin/archdiver"
  ln -s "/opt/archdiver/ArchDiver.GUI" "$DEB_ROOT/usr/bin/archdiver-gui"
  cp "$REPO_ROOT/installer/linux/archdiver.desktop" "$DEB_ROOT/usr/share/applications/archdiver.desktop"
  cp "$REPO_ROOT/installer/assets/archdiver.png" "$DEB_ROOT/usr/share/icons/hicolor/512x512/apps/archdiver.png"

  INSTALLED_KB="$(du -sk "$DEB_ROOT/opt/archdiver" | awk '{print $1}')"
  cat > "$DEB_ROOT/DEBIAN/control" <<EOF
Package: archdiver
Version: ${CLEAN_VERSION}
Section: devel
Priority: optional
Architecture: ${DEB_ARCH}
Installed-Size: ${INSTALLED_KB}
Maintainer: Sirapob Phasut and Khunakorn Pattayakorn <https://github.com/Yet-Another-Software-Team/ArchDiver>
Description: AI-driven architectural smell detector (Desktop GUI and CLI)
 ArchDiver analyzes software codebases using Tree-sitter and Graph Neural
 Networks to visualize component dependencies and detect architectural smells.
EOF

  DEB_OUT="$DIST_DIR/archdiver_${CLEAN_VERSION}_${DEB_ARCH}.deb"
  dpkg-deb --build --root-owner-group "$DEB_ROOT" "$DEB_OUT"
  PRODUCED+=("$DEB_OUT")
fi

# macOS .app bundle + .dmg
if [[ "$RID" == osx-* ]] && [[ "$(uname -s)" == "Darwin" ]]; then
  echo "==> Building macOS ArchDiver.app bundle and DMG..."
  APP_ROOT="$STAGE_ROOT/dmg-root/ArchDiver.app"
  mkdir -p "$APP_ROOT/Contents/MacOS" "$APP_ROOT/Contents/Resources"

  cp -a "$BUNDLE_DIR/." "$APP_ROOT/Contents/MacOS/"
  chmod +x "$APP_ROOT/Contents/MacOS/ArchDiver.GUI" "$APP_ROOT/Contents/MacOS/archdiver"

  sed "s/__VERSION__/${CLEAN_VERSION}/g" \
    "$REPO_ROOT/installer/macos/Info.plist.template" > "$APP_ROOT/Contents/Info.plist"

  # Build .icns from PNG if iconutil & sips are available
  if command -v sips >/dev/null 2>&1 && command -v iconutil >/dev/null 2>&1; then
    ICONSET="$STAGE_ROOT/archdiver.iconset"
    mkdir -p "$ICONSET"
    SRC_PNG="$REPO_ROOT/installer/assets/archdiver.png"
    for sz in 16 32 128 256 512; do
      sips -z "$sz" "$sz" "$SRC_PNG" --out "$ICONSET/icon_${sz}x${sz}.png" >/dev/null
    done
    sips -z 32 32 "$SRC_PNG" --out "$ICONSET/icon_16x16@2x.png" >/dev/null
    sips -z 64 64 "$SRC_PNG" --out "$ICONSET/icon_32x32@2x.png" >/dev/null
    sips -z 256 256 "$SRC_PNG" --out "$ICONSET/icon_128x128@2x.png" >/dev/null
    sips -z 512 512 "$SRC_PNG" --out "$ICONSET/icon_256x256@2x.png" >/dev/null
    cp "$SRC_PNG" "$ICONSET/icon_512x512@2x.png"
    iconutil -c icns "$ICONSET" -o "$APP_ROOT/Contents/Resources/archdiver.icns"
  fi

  ln -s /Applications "$STAGE_ROOT/dmg-root/Applications"
  DMG_OUT="$DIST_DIR/ArchDiver-${CLEAN_VERSION}-${RID}.dmg"
  rm -f "$DMG_OUT"
  hdiutil create -volname "ArchDiver ${CLEAN_VERSION}" \
    -srcfolder "$STAGE_ROOT/dmg-root" \
    -ov -format UDZO "$DMG_OUT"
  PRODUCED+=("$DMG_OUT")
fi

echo "==> Writing SHA-256 checksums..."
CHECKSUM_FILE="$DIST_DIR/checksums-${RID}.txt"
: > "$CHECKSUM_FILE"
for f in "${PRODUCED[@]}"; do
  if command -v sha256sum >/dev/null 2>&1; then
    HASH="$(sha256sum "$f" | awk '{print $1}')"
  else
    HASH="$(shasum -a 256 "$f" | awk '{print $1}')"
  fi
  echo "${HASH}  $(basename "$f")" >> "$CHECKSUM_FILE"
done

echo ""
echo "Artifacts created in $DIST_DIR:"
ls -lh "${PRODUCED[@]}" "$CHECKSUM_FILE"
