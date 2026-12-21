#!/bin/bash
# Run the pinned local backend. Provider setup stays in Letta's own configuration.
set -euo pipefail
export LETTA_CONFIG_DIR="${LETTA_CONFIG_DIR:-${XDG_DATA_HOME:-$HOME/.local/share}/MoeMate/letta}"
mkdir -p "$LETTA_CONFIG_DIR"
exec npx --yes --package=@letta-ai/letta-code@0.34.110 letta --backend local server --listen ws://127.0.0.1:4500
