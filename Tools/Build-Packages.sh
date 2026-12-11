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
if command -v cygpath >/dev/null; then
    build_assembly="$(cygpath -u "$build_assembly")"
fi
[[ -f "$build_assembly" ]]
mkdir -p "$output"
output="$(cd "$output" && pwd)"

initializer="$source_root/Tools/InitializePackages/InitializePackages.csproj"
build_assemblies="$(dirname "$build_assembly")"
if command -v cygpath >/dev/null; then
    build_assemblies="$(cygpath -m "$build_assemblies")"
fi
"$dotnet_command" build "$initializer" --nologo -m:1 -nr:false "-p:InnoBuildAssemblies=$build_assemblies"
"$dotnet_command" "$source_root/Tools/InitializePackages/bin/Debug/net10.0/InitializePackages.dll" "$source_root"

build_package() {
    local feature="$1" package_id="$2"
    shift 2
    local project="$source_root/Packages/InnoPlugin.Rendering2D.$feature"
    local dependency dependencies
    if [[ $# -gt 0 ]]; then
        mkdir -p "$project/Plugins"
        for dependency in "$@"; do
            cp "$output/$dependency.iplugin" "$project/Plugins/$dependency.iplugin"
        done
        dependencies="$(IFS=,; echo "$*")"
        set -- --dependencies "$dependencies"
    fi

    local options=(
        --engine-root "$engine_root"
        --dotnet "$dotnet_command"
        --tools-target "$tools_target"
        --project "$project"
        --display-name "InnoPlugin.Rendering2D.$feature"
        --output "$output/$package_id.iplugin"
    )
    if [[ -n "${InnoNativeDependencyManifest:-}" ]]; then
        options+=(--native-dependencies "$InnoNativeDependencyManifest")
    fi
    "$dotnet_command" "$build_assembly" plugin "${options[@]}" "$@"
}

build_package Core rendering-2d-core
build_package Sprites rendering-2d-sprites rendering-2d-core
build_package Lighting rendering-2d-lighting rendering-2d-core rendering-2d-sprites
build_package Tilemap rendering-2d-tilemap rendering-2d-core rendering-2d-sprites
build_package Animation rendering-2d-animation rendering-2d-core rendering-2d-sprites
