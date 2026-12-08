#!/usr/bin/env bash
# Builds QuickFlow release packages. Works on Linux, macOS (cross-compiling the Windows app) and in CI.
# Output (dist/):
#   QuickFlow-<v>-win-x64/                 self-contained app folder (QuickFlow.exe = release EXE)
#   QuickFlow-<v>-win-x64-portable.zip     portable ZIP (data stays next to the EXE)
#   QuickFlow-<v>-Setup-x64.exe            per-user installer (needs makensis)
#   SHA256SUMS.txt
# Usage: build/build.sh [--skip-tests] [--no-installer] [--version X.Y.Z]
set -euo pipefail
cd "$(dirname "$0")/.."
ROOT="$PWD"

SKIP_TESTS=0; NO_INSTALLER=0
VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)"
while [[ $# -gt 0 ]]; do
  case "$1" in
    --skip-tests) SKIP_TESTS=1 ;;
    --no-installer) NO_INSTALLER=1 ;;
    --version) VERSION="${2#v}"; shift ;;
    *) echo "unknown option $1" >&2; exit 2 ;;
  esac
  shift
done
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "invalid version '$VERSION'" >&2; exit 2; }

DIST="$ROOT/dist"
NAME="QuickFlow-$VERSION-win-x64"
APPDIR="$DIST/$NAME"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

echo "==> QuickFlow $VERSION"
rm -rf "$DIST"; mkdir -p "$DIST"

if [[ $SKIP_TESTS -eq 0 ]]; then
  echo "==> Tests (cross-platform suite)"
  dotnet test --project tests/QuickFlow.Tests -c Release
fi

echo "==> Publish self-contained win-x64"
dotnet publish src/QuickFlow.App/QuickFlow.App.csproj -c Release -r win-x64 --self-contained true \
  -p:Version="$VERSION" -p:AssemblyVersion="$VERSION.0" -p:FileVersion="$VERSION.0" \
  -p:PublishReadyToRun=true -p:DebugType=none -p:GenerateDocumentationFile=false \
  -o "$APPDIR"

# Files shown by the app (Settings > About) and used by the installer.
cp LICENSE "$APPDIR/LICENSE.txt"
cp src/QuickFlow.App/Assets/QuickFlow.ico "$APPDIR/QuickFlow.ico"
mkdir -p "$APPDIR/docs"
cp docs/KULLANIM.md docs/USER_GUIDE.md "$APPDIR/docs/"
cp README.md "$APPDIR/README.md"
cp README.en.md "$APPDIR/README.en.md"
cp CHANGELOG.md "$APPDIR/CHANGELOG.md"
[[ -f "$APPDIR/QuickFlow.exe" ]] || { echo "QuickFlow.exe missing" >&2; exit 1; }

echo "==> Portable ZIP"
PORT="$DIST/portable/QuickFlow"
mkdir -p "$PORT"
cp -r "$APPDIR/." "$PORT/"
cat > "$PORT/portable.txt" <<'TXT'
Bu dosya varsa QuickFlow taşınabilir modda çalışır: tüm veriler bu klasördeki "Data" klasöründe tutulur.
When this file exists QuickFlow runs in portable mode: all data is kept in the "Data" folder next to it.
TXT
(cd "$DIST/portable" && rm -f "../$NAME-portable.zip" && \
  if command -v zip >/dev/null; then zip -qr -9 "../$NAME-portable.zip" QuickFlow; \
  else python3 -c "import shutil,sys; shutil.make_archive(sys.argv[1], 'zip', '.', 'QuickFlow')" "../$NAME-portable"; fi)
rm -rf "$DIST/portable"

if [[ $NO_INSTALLER -eq 0 ]]; then
  echo "==> Installer (NSIS)"
  MAKENSIS="$(command -v makensis || true)"
  [[ -n "$MAKENSIS" ]] || { echo "makensis not found (apt install nsis / choco install nsis), or use --no-installer" >&2; exit 1; }
  SRC="$APPDIR"; OUT="$DIST/QuickFlow-$VERSION-Setup-x64.exe"
  if [[ "$(uname -s)" == MINGW* || "$(uname -s)" == MSYS* || "$(uname -s)" == CYGWIN* ]]; then
    SRC="$(cygpath -w "$APPDIR")"; OUT="$(cygpath -w "$OUT")"
  fi
  "$MAKENSIS" -V2 -DVERSION="$VERSION" -DSOURCE_DIR="$SRC" -DOUT_FILE="$OUT" installer/QuickFlow.nsi
fi

echo "==> Checksums"
(cd "$DIST" && sha256sum ./*.zip ./*.exe 2>/dev/null | sed 's# \./# #' > SHA256SUMS.txt; cat SHA256SUMS.txt)
du -sh "$DIST"/* | sed "s#$DIST/##"
echo "==> Done: $DIST"
