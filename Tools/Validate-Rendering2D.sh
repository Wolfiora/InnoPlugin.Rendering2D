#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 1 || $# -gt 3 || ( $# == 3 && "$3" != "--rewrite" ) ]]; then
    echo "Usage: $0 <InnoEngine-root> [smoke-frames] [--rewrite]" >&2
    exit 2
fi

engine_root="$(cd "$1" && pwd)"
source_root="$(cd "$(dirname "$0")/.." && pwd)"
smoke_frames="${2:-3000}"
dotnet_command="${DOTNET_COMMAND:-dotnet}"
editor_project="$engine_root/entry/InnoEngine.Editor/InnoEngine.Editor.csproj"
build_project="$engine_root/entry/InnoEngine.Build/InnoEngine.Build.csproj"
validation_log="$source_root/Logs/Rendering2D-metal-GpuValidation.log"
mode="${3:-}"

if [[ "$(uname -s)" != "Darwin" || "$(uname -m)" != "arm64" ]]; then
    echo "Metal GPU validation requires a macOS arm64 host." >&2
    exit 1
fi
if [[ ! "$smoke_frames" =~ ^[0-9]+$ ]] || (( smoke_frames < 300 )); then
    echo "smoke-frames must be an integer greater than or equal to 300." >&2
    exit 2
fi

(
    cd "$engine_root"
    "$dotnet_command" build "$editor_project" --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false
)

editor_assembly="$(
    cd "$engine_root"
    "$dotnet_command" msbuild "$editor_project" -nologo -getProperty:TargetPath -p:Configuration=Debug -p:DesignTimeBuild=true
)"
editor_assembly="${editor_assembly//$'\r'/}"

temporary_directory="$(mktemp -d)"
trap 'rm -rf "$temporary_directory"' EXIT
project_root="$temporary_directory/Project"
mkdir -p "$project_root"
if [[ "$mode" == "--rewrite" ]]; then
    bash "$source_root/Tools/Build-Packages.sh" "$engine_root" macos-arm64 "$temporary_directory/Packages"
    mkdir -p "$project_root/Assets" "$project_root/Plugins"
    cp "$temporary_directory"/Packages/*.iplugin "$project_root/Plugins/"
    validation_log="$source_root/Logs/Rendering2D-rewrite-metal.log"
else
    cp -R "$source_root/Assets" "$project_root/Assets"
    cp "$source_root/Settings.Project.inno" "$project_root/Settings.Project.inno"
    if [[ -d "$source_root/Plugins" ]]; then cp -R "$source_root/Plugins" "$project_root/Plugins"; fi
fi

mkdir -p "$source_root/Logs"
"$dotnet_command" "$editor_assembly" \
    "$project_root" \
    --graphics-api metal \
    --smoke-frames "$smoke_frames" 2>&1 | tee "$validation_log"

grep -Eq "Rendering initialized with Metal" "$validation_log"
grep -Eq "Smoke frame limit reached after ${smoke_frames} frame\(s\)\." "$validation_log"

if grep -Eq "BGFX FATAL|Unhandled exception|Teardown failure|unknown stable type|Asset import for .* failed:|\[Warn\][[:space:]]+ASSET-REFERENCE" "$validation_log"; then
    echo "Metal GPU validation log contains an import, fatal, teardown, or tombstone-reference failure." >&2
    exit 1
fi

if [[ "$mode" == "--rewrite" ]]; then
    compiler_assembly="$(
        cd "$engine_root"
        "$dotnet_command" msbuild "$build_project" -nologo -getProperty:TargetPath -p:Configuration=Debug -p:DesignTimeBuild=true
    )"
    compiler_assembly="${compiler_assembly//$'\r'/}"
    scripts_options=(scripts --engine-root "$engine_root" --dotnet "$dotnet_command")
    "$dotnet_command" "$compiler_assembly" "${scripts_options[@]}" \
        --project "$project_root" --output "$temporary_directory/InstalledScripts"

    missing_dependency="$temporary_directory/MissingDependency"
    mkdir -p "$missing_dependency/Assets" "$missing_dependency/Plugins"
    cp "$temporary_directory/Packages/rendering-2d-sprites.iplugin" "$missing_dependency/Plugins/"
    dependency_log="$source_root/Logs/Rendering2D-rewrite-missing-dependency.log"
    if "$dotnet_command" "$compiler_assembly" "${scripts_options[@]}" \
        --project "$missing_dependency" --output "$temporary_directory/MissingDependencyScripts" >"$dependency_log" 2>&1; then
        echo "Sprites activated without its required Core package." >&2
        exit 1
    fi
    grep -F "Plugin dependency 'rendering-2d-core' is not installed." "$dependency_log"

    for package in lighting tilemap animation; do
        missing_sprites="$temporary_directory/MissingSprites-$package"
        mkdir -p "$missing_sprites/Assets" "$missing_sprites/Plugins"
        cp "$temporary_directory/Packages/rendering-2d-core.iplugin" \
            "$temporary_directory/Packages/rendering-2d-$package.iplugin" "$missing_sprites/Plugins/"
        dependency_log="$source_root/Logs/Rendering2D-rewrite-$package-missing-sprites.log"
        "$dotnet_command" "$compiler_assembly" "${scripts_options[@]}" \
            --project "$missing_sprites" --output "$missing_sprites/Scripts" >"$dependency_log" 2>&1 && {
                echo "$package activated without its required Sprites package." >&2
                exit 1
            }
        grep -F "Plugin dependency 'rendering-2d-sprites' is not installed." "$dependency_log"
    done

    for feature in Core Sprites Lighting Tilemap Animation; do
        "$dotnet_command" test "$source_root/Tests/Inno.Plugin.Rendering2D.$feature.Tests" \
            --configuration Release --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false -warnaserror \
            --artifacts-path "$temporary_directory/Tests/$feature" \
            "-p:Rendering2DEngineAssemblies=$(dirname "$compiler_assembly")" \
            "-p:Rendering2DScriptOutput=$temporary_directory/InstalledScripts" \
            "-p:Rendering2DSpritesOutput=$temporary_directory/InstalledScripts"
    done
    echo "Rendering2D rewrite package smoke passed. Log: $validation_log"
    exit 0
fi

"$dotnet_command" build "$project_root/Inno.Rendering2D.Editor.Presentation.csproj" \
    -p:NuGetAudit=false \
    --disable-build-servers \
    -m:1 \
    -warnaserror

(
    cd "$engine_root"
    "$dotnet_command" build "$build_project" --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false
)
compiler_assembly="$(
    cd "$engine_root"
    "$dotnet_command" msbuild "$build_project" -nologo -getProperty:TargetPath -p:Configuration=Debug -p:DesignTimeBuild=true
)"
compiler_assembly="${compiler_assembly//$'\r'/}"
"$dotnet_command" "$compiler_assembly" scripts --engine-root "$engine_root" \
    --dotnet "$dotnet_command" --project "$project_root" --output "$project_root/Library/Validation/Scripts" --ide

echo "Rendering2D Metal GPU validation passed. Log: $validation_log"

"$dotnet_command" test "$source_root/Tests/Inno.Plugin.Rendering2D.Tests/Inno.Plugin.Rendering2D.Tests.csproj" \
    --configuration Release --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false -warnaserror \
    --artifacts-path "$project_root/Library/Validation/Tests" \
    --results-directory "$source_root/Logs/Authoring-Metal" --logger 'trx;LogFileName=authoring.trx' \
    "-p:Rendering2DEngineAssemblies=$(dirname "$compiler_assembly")" \
    "-p:Rendering2DScriptOutput=$project_root/Library/Validation/Scripts"
