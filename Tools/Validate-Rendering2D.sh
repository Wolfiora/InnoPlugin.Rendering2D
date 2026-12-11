#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 1 || $# -gt 4 || ( $# -ge 3 && "$3" != "--rewrite" ) ]]; then
    echo "Usage: $0 <InnoEngine-root> [smoke-frames] [--rewrite [metal|d3d11|d3d12|vulkan]]" >&2
    exit 2
fi

engine_root="$(cd "$1" && pwd)"
source_root="$(cd "$(dirname "$0")/.." && pwd)"
smoke_frames="${2:-3000}"
dotnet_command="${DOTNET_COMMAND:-dotnet}"
editor_project="$engine_root/entry/InnoEngine.Editor/InnoEngine.Editor.csproj"
build_project="$engine_root/entry/InnoEngine.Build/InnoEngine.Build.csproj"
mode="${3:-}"
graphics_api="${4:-metal}"
validation_log="$source_root/Logs/Rendering2D-${graphics_api}-GpuValidation.log"

case "$(uname -s):$(uname -m):$graphics_api:$mode" in
    Darwin:arm64:metal:*)
        tools_target=macos-arm64
        renderer=Metal
        ;;
    MINGW64_NT-*:x86_64:d3d11:--rewrite)
        tools_target=windows-x64
        renderer=Direct3D11
        ;;
    MINGW64_NT-*:x86_64:d3d12:--rewrite)
        tools_target=windows-x64
        renderer=Direct3D12
        ;;
    MINGW64_NT-*:x86_64:vulkan:--rewrite)
        tools_target=windows-x64
        renderer=Vulkan
        ;;
    *)
        echo "GPU validation requires macOS ARM64 with Metal or Windows x64 with a supported backend." >&2
        exit 1
        ;;
esac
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
if [[ "$tools_target" == "windows-x64" ]]; then
    editor_assembly="$(cygpath -u "$editor_assembly")"
fi
[[ -f "$editor_assembly" ]]

temporary_directory="$(mktemp -d)"
trap 'rm -rf "$temporary_directory"' EXIT
project_root="$temporary_directory/Project"
mkdir -p "$project_root"
if [[ "$mode" == "--rewrite" ]]; then
    bash "$source_root/Tools/Build-Packages.sh" "$engine_root" "$tools_target" "$temporary_directory/Packages"
    mkdir -p "$project_root/Assets" "$project_root/Plugins"
    cp "$temporary_directory"/Packages/*.iplugin "$project_root/Plugins/"
    validation_log="$source_root/Logs/Rendering2D-rewrite-$graphics_api.log"
else
    cp -R "$source_root/Assets" "$project_root/Assets"
    cp "$source_root/Settings.Project.inno" "$project_root/Settings.Project.inno"
    if [[ -d "$source_root/Plugins" ]]; then cp -R "$source_root/Plugins" "$project_root/Plugins"; fi
fi

mkdir -p "$source_root/Logs"
"$dotnet_command" "$editor_assembly" \
    "$project_root" \
    --graphics-api "$graphics_api" \
    --smoke-frames "$smoke_frames" 2>&1 | tee "$validation_log"

grep -F "Rendering initialized with $renderer" "$validation_log"
grep -Eq "Smoke frame limit reached after ${smoke_frames} frame\(s\)\." "$validation_log"

if grep -Eq "BGFX FATAL|Unhandled exception|Teardown failure|Microsoft Basic Render Driver|SwiftShader|llvmpipe|\bWARP\b|unknown stable type|Asset import for .* failed:|\[Warn\][[:space:]]+ASSET-REFERENCE" "$validation_log"; then
    echo "GPU validation log contains a software renderer, import, fatal, teardown, or tombstone-reference failure." >&2
    exit 1
fi

if [[ "$mode" == "--rewrite" ]]; then
    compiler_assembly="$(
        cd "$engine_root"
        "$dotnet_command" msbuild "$build_project" -nologo -getProperty:TargetPath -p:Configuration=Debug -p:DesignTimeBuild=true
    )"
    compiler_assembly="${compiler_assembly//$'\r'/}"
    if [[ "$tools_target" == "windows-x64" ]]; then
        compiler_assembly="$(cygpath -u "$compiler_assembly")"
    fi
    [[ -f "$compiler_assembly" ]]
    compiler_directory="$(dirname "$compiler_assembly")"
    installed_scripts="$temporary_directory/InstalledScripts"
    if [[ "$tools_target" == "windows-x64" ]]; then
        compiler_directory="$(cygpath -m "$compiler_directory")"
        installed_scripts="$(cygpath -m "$installed_scripts")"
    fi
    scripts_options=(scripts --engine-root "$engine_root" --dotnet "$dotnet_command")
    "$dotnet_command" "$compiler_assembly" "${scripts_options[@]}" \
        --project "$project_root" --output "$installed_scripts" --include-plugin-assemblies

    missing_dependency="$temporary_directory/MissingDependency"
    mkdir -p "$missing_dependency/Assets" "$missing_dependency/Plugins"
    cp "$temporary_directory/Packages/rendering-2d-sprites.iplugin" "$missing_dependency/Plugins/"
    dependency_log="$source_root/Logs/Rendering2D-rewrite-$graphics_api-missing-core.log"
    if "$dotnet_command" "$compiler_assembly" "${scripts_options[@]}" \
        --project "$missing_dependency" --output "$temporary_directory/MissingDependencyScripts" >"$dependency_log" 2>&1; then
        echo "Sprites activated without its required Core package." >&2
        exit 1
    fi
    grep -F "Plugin dependency 'rendering-2d-core' is not installed." "$dependency_log"

    for package in lighting tilemap; do
        missing_sprites="$temporary_directory/MissingSprites-$package"
        mkdir -p "$missing_sprites/Assets" "$missing_sprites/Plugins"
        cp "$temporary_directory/Packages/rendering-2d-core.iplugin" \
            "$temporary_directory/Packages/rendering-2d-$package.iplugin" "$missing_sprites/Plugins/"
        dependency_log="$source_root/Logs/Rendering2D-rewrite-$graphics_api-$package-missing-sprites.log"
        "$dotnet_command" "$compiler_assembly" "${scripts_options[@]}" \
            --project "$missing_sprites" --output "$missing_sprites/Scripts" >"$dependency_log" 2>&1 && {
                echo "$package activated without its required Sprites package." >&2
                exit 1
            }
        grep -F "Plugin dependency 'rendering-2d-sprites' is not installed." "$dependency_log"
    done

    for feature in Core Sprites Lighting Tilemap; do
        "$dotnet_command" test "$source_root/Tests/Inno.Plugin.Rendering2D.$feature.Tests" \
            --configuration Release --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false -warnaserror \
            --artifacts-path "$temporary_directory/Tests/$feature" \
            "-p:Rendering2DEngineAssemblies=$compiler_directory" \
            "-p:Rendering2DScriptOutput=$installed_scripts" \
            "-p:Rendering2DSpritesOutput=$installed_scripts"
    done

    if [[ -n "${RENDERING2D_PACKAGE_ARTIFACTS:-}" ]]; then
        mkdir -p "$RENDERING2D_PACKAGE_ARTIFACTS"
        cp "$temporary_directory"/Packages/*.iplugin "$RENDERING2D_PACKAGE_ARTIFACTS/"
    fi

    echo "Rendering2D package smoke passed on $graphics_api. Log: $validation_log"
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
