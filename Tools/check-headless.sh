#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(awk '/^m_EditorVersion:/ {print $2}' ProjectSettings/ProjectVersion.txt)
base=${UNITY_SCRIPTING:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/Resources/Scripting}
runtime="$base/NetCoreRuntime"
export DOTNET_CLI_HOME="$PWD/Temp"
mkdir -p Evidence
out=$(mktemp -d "$PWD/Evidence/headless.XXXXXXXX")
if [[ ! -x "$runtime/dotnet" ]];then
    runtime=$(dirname "$(readlink -f "$(command -v dotnet)")")
    compiler="$runtime/sdk/$(dotnet --version)/Roslyn/bincore/csc.dll"
else
    compiler="$base/DotNetSdkRoslyn/csc.dll"
fi
refs=()
versions=("$runtime"/shared/Microsoft.NETCore.App/*)
reference="$(printf "%s\n" "${versions[@]}" | sort -V | tail -1)"
for dll in "$reference"/*.dll;do refs+=("-r:$dll");done
compile(){
    "$runtime/dotnet" "$compiler" -nologo -langversion:9 -nostdlib "${refs[@]}" "$@"
}
compile -target:library -out:"$out/MoeMate.Core.dll" Packages/com.moemate.core/Runtime/*.cs
refs+=("-r:$out/MoeMate.Core.dll")
compile -target:library -out:"$out/MoeMate.Application.dll" Packages/com.moemate.application/Runtime/*.cs
compile -target:library -out:"$out/MoeMate.Storage.dll" Packages/com.moemate.storage/Runtime/*.cs
refs+=("-r:$out/MoeMate.Application.dll")
compile -target:library -out:"$out/MoeMate.Flat.dll" Packages/com.moemate.flat/Runtime/*.cs
refs+=("-r:$out/MoeMate.Storage.dll")
compile -target:exe -out:"$out/Host.dll" -r:"$out/MoeMate.Flat.dll" Samples/Headless/Program.cs
echo '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.0"},"rollForward":"LatestMajor"}}' >"$out/Host.runtimeconfig.json"
"$runtime/dotnet" "$out/Host.dll" Samples/Minimal/StreamingAssets "$@"
