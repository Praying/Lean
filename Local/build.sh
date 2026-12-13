#!/usr/bin/env bash
# Build the local Lean checkout and sibling brokerage forks together.
set -euo pipefail
cd "$(dirname "$0")/.."
case ${1:-} in ''|--images) ;; *) echo 'Usage: Local/build.sh [--images]' >&2; exit 2;; esac
export DOTNET_CLI_TELEMETRY_OPTOUT=1
# Let the SDK resolve plugin dependencies and write them into the Launcher manifest.
dotnet build Launcher -c Release -m:3 --nologo -clp:ErrorsOnly \
    -p:CustomAfterMicrosoftCommonTargets="$PWD/Local/Brokerages.targets"
dotnet build Report -c Release -m:3 --nologo -clp:ErrorsOnly
bin=Launcher/bin/Release
if [[ ! -x Local/.venv/bin/python ]]; then
    uv venv --managed-python --python 3.12 Local/.venv
fi
uv pip install --python Local/.venv/bin/python -r Local/requirements.txt -r Local/research.txt
[[ ${1:-} == --images ]] || exit 0

# Stage only runtime artifacts. No source tree, data, project configs or credentials in build context.
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
py=$(uv python find --managed-python 3.12)
mkdir -p "$stage/python" "$stage/engine" "$stage/report"
# uv's standalone CPython distribution is relocatable. Never copy user-installed packages.
base=$(dirname "$(dirname "$(realpath "$py")")")
tar -C "$base" --exclude=site-packages --exclude=__pycache__ --exclude='*.a' -cf - bin/python3.12 lib | tar -C "$stage/python" -xf -
ln -s python3.12 "$stage/python/bin/python"
ln -s python3.12 "$stage/python/bin/python3"
site="$stage/python/lib/python3.12/site-packages"
uv pip install --python "$py" --target "$site" -r Local/requirements.txt pip
# Only the additional notebook packages go into the research layer.
uv pip install --python "$py" --target "$stage/notebook" -r Local/research.txt -r Local/requirements.txt
for package in "$site"/*; do rm -rf "$stage/notebook/${package##*/}"; done
cp -r "$bin"/{*.dll,*.deps.json,*.runtimeconfig.json,*.py,pythonnet,runtimes} "$stage/engine/"
cp -r Report/bin/Release/{QuantConnect.Report.*,ReportCharts.py,css,template.html} "$stage/report/"
# Report needs a few assemblies not referenced by the launcher.
for dll in Report/bin/Release/*.dll; do
    [[ -f "$stage/engine/${dll##*/}" ]] || cp "$dll" "$stage/report/"
done
find "$stage" \( -name '*.pdb' -o -name '*.pyc' \) -delete
cp Local/{Dockerfile,start.sh} "$stage/"
docker build --target engine -t "lean-local:${LEAN_TAG:-dev}" "$stage"
docker build --target research -t "lean-local-research:${LEAN_TAG:-dev}" "$stage"
