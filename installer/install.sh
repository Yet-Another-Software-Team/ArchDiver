#!/usr/bin/env sh
set -eu

COMPONENT="all"
VERSION="latest"
PREFIX="${HOME}/.local"
REPO="Yet-Another-Software-Team/ArchDiver"
LOCAL_DIR=""
UNINSTALL=0

usage() {
  cat <<EOF
ArchDiver Installer (Linux & macOS)

Usage:
  install.sh [options]

Options:
  --component <all|cli|gui>   Component to install (default: all)
  --version <latest|vX.Y.Z>   Release version to install (default: latest)
  --prefix <path>             Install prefix (default: \$HOME/.local)
  --local-dir <path>          Install from local archive directory (offline mode)
  --uninstall                 Remove ArchDiver binaries, shortcuts, and app files
  -h, --help                  Show this help message
EOF
}

while [ $# -gt 0 ]; do
  case "$1" in
    --component) COMPONENT="$2"; shift 2 ;;
    --version)   VERSION="$2"; shift 2 ;;
    --prefix)    PREFIX="$2"; shift 2 ;;
    --repo)      REPO="$2"; shift 2 ;;
    --local-dir) LOCAL_DIR="$2"; shift 2 ;;
    --uninstall) UNINSTALL=1; shift 1 ;;
    -h|--help)   usage; exit 0 ;;
    *) echo "Unknown option: $1" >&2; usage >&2; exit 1 ;;
  esac
done

case "$COMPONENT" in
  all|cli|gui) ;;
  *) echo "Invalid --component '$COMPONENT'. Expected: all, cli, or gui." >&2; exit 1 ;;
esac

INSTALL_LIB="${PREFIX}/lib/archdiver"
BIN_DIR="${PREFIX}/bin"
LINUX_DESKTOP="${HOME}/.local/share/applications/archdiver.desktop"
MAC_APP="${HOME}/Applications/ArchDiver.app"

if [ "$UNINSTALL" -eq 1 ]; then
  echo "Uninstalling ArchDiver..."
  rm -f "${BIN_DIR}/archdiver" "${BIN_DIR}/archdiver-gui"
  rm -rf "${INSTALL_LIB}"
  rm -f "${LINUX_DESKTOP}"
  rm -rf "${MAC_APP}"
  echo "ArchDiver uninstalled successfully."
  exit 0
fi

OS="$(uname -s)"
ARCH="$(uname -m)"
case "$OS" in
  Linux)  OS_PART="linux" ;;
  Darwin) OS_PART="osx" ;;
  *) echo "Unsupported operating system: $OS" >&2; exit 1 ;;
esac
case "$ARCH" in
  x86_64|amd64)  ARCH_PART="x64" ;;
  arm64|aarch64) ARCH_PART="arm64" ;;
  *) echo "Unsupported CPU architecture: $ARCH" >&2; exit 1 ;;
esac
RID="${OS_PART}-${ARCH_PART}"

case "$COMPONENT" in
  cli) ASSET_PREFIX="archdiver-cli" ;;
  gui) ASSET_PREFIX="archdiver-gui" ;;
  all) ASSET_PREFIX="archdiver-bundle" ;;
esac

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

ARCHIVE_PATH=""
EXPECTED_HASH=""

verify_sha256() {
  file="$1"
  expected="$2"
  if command -v sha256sum >/dev/null 2>&1; then
    actual="$(sha256sum "$file" | awk '{print $1}')"
  elif command -v shasum >/dev/null 2>&1; then
    actual="$(shasum -a 256 "$file" | awk '{print $1}')"
  else
    echo "Warning: neither sha256sum nor shasum found; skipping checksum verification." >&2
    return 0
  fi
  if [ "$actual" != "$expected" ]; then
    echo "Error: SHA-256 checksum mismatch for $(basename "$file")!" >&2
    echo "  Expected: $expected" >&2
    echo "  Actual:   $actual" >&2
    exit 1
  fi
  echo "  Checksum verified."
}

if [ -n "$LOCAL_DIR" ]; then
  ARCHIVE_PATH="$(find "$LOCAL_DIR" -maxdepth 1 -name "${ASSET_PREFIX}-*-${RID}.tar.gz" | head -n 1)"
  if [ -z "$ARCHIVE_PATH" ] || [ ! -f "$ARCHIVE_PATH" ]; then
    echo "Error: Could not find '${ASSET_PREFIX}-*-${RID}.tar.gz' in '${LOCAL_DIR}'." >&2
    exit 1
  fi
  ARCHIVE_NAME="$(basename "$ARCHIVE_PATH")"
  for cf in "$LOCAL_DIR"/checksums*.txt; do
    if [ -f "$cf" ]; then
      line="$(grep "  ${ARCHIVE_NAME}$" "$cf" || true)"
      if [ -n "$line" ]; then
        EXPECTED_HASH="$(echo "$line" | awk '{print $1}')"
        break
      fi
    fi
  done
  echo "Installing ArchDiver (${COMPONENT}, ${RID}) from local archive: ${ARCHIVE_NAME}"
else
  if ! command -v curl >/dev/null 2>&1; then
    echo "Error: curl is required to download ArchDiver releases." >&2
    exit 1
  fi

  if [ "$VERSION" = "latest" ]; then
    API_URL="https://api.github.com/repos/${REPO}/releases/latest"
  else
    TAG="$VERSION"
    case "$TAG" in v*) ;; *) TAG="v${TAG}" ;; esac
    API_URL="https://api.github.com/repos/${REPO}/releases/tags/${TAG}"
  fi

  echo "Fetching release metadata from ${REPO} (${VERSION})..."
  RELEASE_JSON="$(curl -fsSL -H "User-Agent: ArchDiver-Installer" "$API_URL")"
  TAG_NAME="$(printf '%s' "$RELEASE_JSON" | sed -n 's/.*"tag_name"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' | head -n 1)"
  if [ -z "$TAG_NAME" ]; then
    echo "Error: Could not resolve release tag from GitHub API." >&2
    exit 1
  fi
  CLEAN_VER="${TAG_NAME#v}"
  ARCHIVE_NAME="${ASSET_PREFIX}-${CLEAN_VER}-${RID}.tar.gz"
  DOWNLOAD_URL="https://github.com/${REPO}/releases/download/${TAG_NAME}/${ARCHIVE_NAME}"

  ARCHIVE_PATH="${TMP_DIR}/${ARCHIVE_NAME}"
  echo "Downloading ${ARCHIVE_NAME} (${TAG_NAME})..."
  curl -fL --progress-bar "$DOWNLOAD_URL" -o "$ARCHIVE_PATH"

  CHECKSUM_URL="https://github.com/${REPO}/releases/download/${TAG_NAME}/checksums.txt"
  if curl -fsSL "$CHECKSUM_URL" -o "${TMP_DIR}/checksums.txt" 2>/dev/null; then
    line="$(grep "  ${ARCHIVE_NAME}$" "${TMP_DIR}/checksums.txt" || true)"
    if [ -n "$line" ]; then
      EXPECTED_HASH="$(echo "$line" | awk '{print $1}')"
    fi
  fi
fi

if [ -n "$EXPECTED_HASH" ]; then
  echo "Verifying SHA-256 checksum..."
  verify_sha256 "$ARCHIVE_PATH" "$EXPECTED_HASH"
fi

echo "Installing files to ${INSTALL_LIB}..."
rm -rf "$INSTALL_LIB"
mkdir -p "$INSTALL_LIB" "$BIN_DIR"
tar -xzf "$ARCHIVE_PATH" -C "$INSTALL_LIB"

if [ "$COMPONENT" = "all" ] || [ "$COMPONENT" = "cli" ]; then
  if [ -f "${INSTALL_LIB}/archdiver" ]; then
    chmod +x "${INSTALL_LIB}/archdiver"
    ln -sf "${INSTALL_LIB}/archdiver" "${BIN_DIR}/archdiver"
    echo "  Installed CLI command: ${BIN_DIR}/archdiver"
  fi
fi

if [ "$COMPONENT" = "all" ] || [ "$COMPONENT" = "gui" ]; then
  if [ -f "${INSTALL_LIB}/ArchDiver.GUI" ]; then
    chmod +x "${INSTALL_LIB}/ArchDiver.GUI"
    ln -sf "${INSTALL_LIB}/ArchDiver.GUI" "${BIN_DIR}/archdiver-gui"
    echo "  Installed GUI command: ${BIN_DIR}/archdiver-gui"

    if [ "$OS_PART" = "linux" ]; then
      mkdir -p "$(dirname "$LINUX_DESKTOP")"
      cat > "$LINUX_DESKTOP" <<EOF
[Desktop Entry]
Name=ArchDiver
Comment=AI-driven architecture dependency graph and smell explorer
Exec=${INSTALL_LIB}/ArchDiver.GUI %f
Terminal=false
Type=Application
Categories=Development;IDE;
StartupWMClass=ArchDiver.GUI
EOF
      echo "  Created desktop entry: ${LINUX_DESKTOP}"
    elif [ "$OS_PART" = "osx" ]; then
      mkdir -p "${MAC_APP}/Contents/MacOS"
      cat > "${MAC_APP}/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>ArchDiver</string>
  <key>CFBundleIdentifier</key><string>io.github.yetanothersoftwareteam.archdiver</string>
  <key>CFBundleExecutable</key><string>launch</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
EOF
      cat > "${MAC_APP}/Contents/MacOS/launch" <<EOF
#!/usr/bin/env sh
exec "${INSTALL_LIB}/ArchDiver.GUI" "\$@"
EOF
      chmod +x "${MAC_APP}/Contents/MacOS/launch"
      echo "  Created macOS app launcher: ${MAC_APP}"
    fi
  fi
fi

echo ""
echo "ArchDiver (${COMPONENT}) installed successfully!"
case ":${PATH}:" in
  *":${BIN_DIR}:"*) ;;
  *)
    echo "Note: '${BIN_DIR}' is not in your PATH. Add this line to your shell profile (~/.bashrc or ~/.zshrc):"
    echo "  export PATH=\"${BIN_DIR}:\$PATH\""
    ;;
esac
