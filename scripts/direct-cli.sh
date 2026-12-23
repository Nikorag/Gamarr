#!/usr/bin/env bash
# Build and run the Direct indexer/download-client test harness (src/DirectCli) against your working tree.
#
#   scripts/direct-cli.sh <system> <title> [options]          (--help for options)
#   scripts/direct-cli.sh snes "super mario world"
#   scripts/direct-cli.sh nds "pokemon black" --list
#   scripts/direct-cli.sh ps2 "ico" -o ~/Downloads -v
#
# By default it runs in a Linux .NET 8 container (podman or docker), like the published image. macOS's
# revocation check fails for hosts on Let's Encrypt certs, and the repo pins SDK 8.0.405.
# The build runs on a copy of src/ (and Logo/) in a cached volume, so your local obj/ and _output/ are left alone.
#
#   --native            build and run on this machine instead (needs a .NET SDK)
#   -o, --out <dir>     where the finished file goes (default: current directory)
#   --flaresolverr <url>  FlareSolverr server (default: $FLARESOLVERR_URL). In the container, localhost/127.0.0.1
#                         is pointed at your machine, so http://localhost:8191 works. Use Gamarr's image (phone
#                         emulation, needed for RomsFun's "Restricted PC" ROMs), built from this working tree:
#                           podman build -t gamarr-flaresolverr docker/flaresolverr
#                           podman run -d --name flaresolverr -p 8191:8191 gamarr-flaresolverr
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
IMAGE="${DIRECT_CLI_IMAGE:-mcr.microsoft.com/dotnet/sdk:8.0}"

native=""
out="$PWD"
flaresolverr="${FLARESOLVERR_URL:-}"
args=()
while [ $# -gt 0 ]; do
  case "$1" in
    --native) native=1 ;;
    -o|--out) out="$2"; shift ;;
    --flaresolverr) flaresolverr="$2"; shift ;;
    *) args+=("$1") ;;
  esac
  shift
done
mkdir -p "$out"
out="$(cd "$out" && pwd)"

if [ -n "$native" ]; then
  (cd "$ROOT/src/DirectCli" && dotnet build -c Debug -nologo -v quiet -p:SolutionDir="$ROOT/src/" >&2)
  FLARESOLVERR_URL="$flaresolverr" exec dotnet "$ROOT/_temp/bin/Debug/DirectCli/net8.0/direct-cli.dll" --out "$out" ${args[@]+"${args[@]}"}
fi

engine="$(command -v podman || command -v docker || true)"
if [ -z "$engine" ]; then
  echo "Neither podman nor docker found; use --native to run on this machine." >&2
  exit 1
fi

# Inside the container, localhost is the container itself; point it at the host instead.
host_alias="host.docker.internal"
case "$engine" in *podman) host_alias="host.containers.internal" ;; esac
flaresolverr="$(printf '%s' "$flaresolverr" | sed -E "s#^(https?://)(localhost|127\.0\.0\.1)([:/]|$)#\1${host_alias}\3#")"

tty=()
[ -t 0 ] && [ -t 1 ] && tty=(-it)

exec "$engine" run --rm ${tty[@]+"${tty[@]}"} \
  -v "$ROOT:/repo:ro" \
  -v "$out:/out" \
  -v gamarr-direct-cli-work:/work \
  -v gamarr-direct-cli-nuget:/root/.nuget/packages \
  -e DIRECT_CLI_HOST_OUT="$out" \
  -e FLARESOLVERR_URL="$flaresolverr" \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 \
  "$IMAGE" bash -c '
    set -e
    mkdir -p /work/src /work/Logo
    cp -a /repo/src/. /work/src/ && cp -a /repo/Logo/. /work/Logo/ && cp /repo/global.json /repo/.editorconfig /work/
    cd /work/src/DirectCli
    dotnet build -c Debug -v quiet -p:SolutionDir=/work/src/ >&2 || { echo "Build failed" >&2; exit 1; }
    exec dotnet /work/_temp/bin/Debug/DirectCli/net8.0/direct-cli.dll --out /out "$@"
  ' direct-cli ${args[@]+"${args[@]}"}
