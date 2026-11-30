# OmniRoute for this project only: programme and data stay in .omniroute/ (git-ignored).
#   Tools\omniroute.ps1                           gateway and dashboard on http://localhost:20128
#   Tools\omniroute.ps1 run claude --model <id>   Claude Code through the gateway, that window only
$root = Split-Path $PSScriptRoot -Parent
$env:DATA_DIR = Join-Path $root '.omniroute\data'
# Its default is every network interface with no key: anyone on the LAN could spend the owner's providers.
$env:OMNIROUTE_SERVER_HOST = '127.0.0.1'
& (Join-Path $root '.omniroute\node_modules\.bin\omniroute.cmd') @args
