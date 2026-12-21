#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(awk '/^m_EditorVersion:/ {print $2}' ProjectSettings/ProjectVersion.txt)
base="${UNITY_SCRIPTING:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/Resources/Scripting}"
runtime="$base/NetCoreRuntime"
export DOTNET_CLI_HOME="$PWD/Temp"
mkdir -p Evidence
out=$(mktemp -d "$PWD/Evidence/letta.XXXXXXXX")
refs=()
for dll in "$runtime"/shared/Microsoft.NETCore.App/*/*.dll;do refs+=("-r:$dll");done
json=$(find Library/PackageCache/com.unity.nuget.newtonsoft-json* -path '*/Runtime/Newtonsoft.Json.dll' | head -1)
"$runtime/dotnet" "$base/DotNetSdkRoslyn/csc.dll" -nologo -langversion:9 -target:exe -nostdlib "${refs[@]}" -r:"$json" -out:"$out/LettaCheck.dll" Assets/MoeMate/Desktop/Agent/{LettaSession,AgentReminders,LettaService,LettaProvider,PersonaSync}.cs Packages/com.moemate.storage/Runtime/AtomicFile.cs Packages/com.moemate.core/Runtime/Reminders.cs Tools/LettaCheck.cs
cp "$json" "$out/"
echo '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.0"},"rollForward":"LatestMajor"}}' > "$out/LettaCheck.runtimeconfig.json"
if [[ $# -eq 0 ]];then
    node Tools/letta-fixture.cjs "$out/fixture-state.json" > "$out/fixture.log" 2>&1 &
    fixture=$!
    trap 'kill "$fixture" 2>/dev/null || true' EXIT
    sleep 1
    kill -0 "$fixture"
fi
"$runtime/dotnet" "$out/LettaCheck.dll" "$out" "$@"
