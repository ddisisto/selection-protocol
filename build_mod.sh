#!/bin/bash
# Build and deploy Selection Protocol BepInEx plugin

set -e

# dotnet SDK installed user-local via dotnet-install.sh (~/.dotnet)
export PATH="$PATH:$HOME/.dotnet:$HOME/.dotnet/tools"

if ! command -v dotnet &> /dev/null; then
    echo "❌ dotnet not found (install .NET SDK, e.g. dotnet-install.sh --channel 8.0 --install-dir ~/.dotnet)"
    exit 1
fi

GAME_DIR="$HOME/.steam/steam/steamapps/common/The Bibites"
PLUGIN_DIR="$GAME_DIR/BepInEx/plugins"
PROJECT_DIR="$(dirname "$0")/mod"

if [ ! -d "$PLUGIN_DIR" ]; then
    echo "❌ BepInEx plugins dir not found: $PLUGIN_DIR (is BepInEx installed in the game dir?)"
    exit 1
fi

echo "=== Building Selection Protocol Plugin ==="
cd "$PROJECT_DIR"
dotnet build -c Release

echo ""
echo "=== Deploying to game ==="
cp bin/Release/netstandard2.1/SelectionProtocol.dll "$PLUGIN_DIR/"
echo "✅ Plugin deployed to: $PLUGIN_DIR/SelectionProtocol.dll"

echo ""
echo "=== Next steps ==="
echo "1. Restart The Bibites to load new plugin version"
echo "2. Check BepInEx log: cat \"$GAME_DIR/BepInEx/LogOutput.log\""
echo "3. Test endpoint: curl http://localhost:5001/health"
