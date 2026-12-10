#!/usr/bin/env bash
set -euo pipefail

if [[ $# != 3 ]]; then
    echo "Usage: $0 <InnoEngine-root> <tools-target> <output-directory>" >&2
    exit 2
fi

engine_root="$(cd "$1" && pwd)"
source_root="$(cd "$(dirname "$0")/.." && pwd)"
tools_target="$2"
output="$3"
dotnet_command="${DOTNET_COMMAND:-dotnet}"
build_project="$engine_root/entry/InnoEngine.Build/InnoEngine.Build.csproj"

"$dotnet_command" build "$build_project" --nologo -m:1 -nr:false
build_assembly="$(cd "$engine_root" && "$dotnet_command" msbuild "$build_project" -nologo -getProperty:TargetPath -p:DesignTimeBuild=true | tail -n 1)"
build_assembly="${build_assembly//$'\r'/}"
[[ -f "$build_assembly" ]]
mkdir -p "$output"
output="$(cd "$output" && pwd)"

build_package() {
    local feature="$1" package_id="$2"
    shift 2
    local options=(
        --engine-root "$engine_root"
        --tools-target "$tools_target"
        --project "$source_root/Packages/InnoPlugin.Rendering2D.$feature"
        --display-name "InnoPlugin.Rendering2D.$feature"
        --output "$output/$package_id.iplugin"
    )
    "$dotnet_command" "$build_assembly" plugin "${options[@]}" "$@"
}

build_package Core rendering-2d-core
sprites_plugins="$source_root/Packages/InnoPlugin.Rendering2D.Sprites/Plugins"
mkdir -p "$sprites_plugins"
cp "$output/rendering-2d-core.iplugin" "$sprites_plugins/rendering-2d-core.iplugin"
build_package Sprites rendering-2d-sprites --dependencies rendering-2d-core
