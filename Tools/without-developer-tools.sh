#!/bin/bash
# Acceptance harness only; does not change the machine's selected developer tools.
set -euo pipefail
evidence="$1"
shift
mkdir -p "$evidence"
evidence=$(cd "$evidence" && pwd)
guard="$evidence/blocked-tools"
mkdir -p "$guard"
export MOEMATE_BLOCKED_TOOLS_LOG="$evidence/blocked-tools.log"
for tool in git xcrun xcodebuild clang gcc node npm npx curl wget; do
    cat > "$guard/$tool" <<'SH'
#!/bin/sh
echo "$0 $*" >> "$MOEMATE_BLOCKED_TOOLS_LOG"
echo "System developer/download tool disabled by MoeMate acceptance harness" >&2
exit 127
SH
    chmod +x "$guard/$tool"
done
export PATH="$guard:/usr/bin:/bin:/usr/sbin:/sbin"
export DEVELOPER_DIR="$guard/no-command-line-tools"
export GIT_CONFIG_GLOBAL=/dev/null
export HTTP_PROXY=http://127.0.0.1:9 HTTPS_PROXY=http://127.0.0.1:9
export NO_PROXY=127.0.0.1,localhost
if /usr/bin/git --version > "$evidence/system-git-negative-control.log" 2>&1; then
    echo 'Expected Apple system Git to fail with Command Line Tools disabled' >&2
    exit 1
fi
if [[ "${MOEMATE_NETWORK_SANDBOX:-0}" == 1 ]]; then
    # Permit the local model/service only; no registry, telemetry or download hosts.
    # The .NET test host otherwise uses IPv4-mapped IPv6, outside Seatbelt's localhost rule.
    export DOTNET_SYSTEM_NET_DISABLEIPV6=1
    /usr/bin/sandbox-exec -p '(version 1) (allow default) (deny network-outbound (remote ip "*:*")) (allow network-outbound (remote ip "localhost:*"))' "$@"
else
    "$@"
fi
if [[ -s "$MOEMATE_BLOCKED_TOOLS_LOG" ]]; then
    echo "Unexpected system dependency invocation; see $MOEMATE_BLOCKED_TOOLS_LOG" >&2
    exit 1
fi
