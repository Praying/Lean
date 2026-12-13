#!/bin/sh
set -eu
export LEAN_RESEARCH_CONFIG="$PWD/config.json"
exec python -m jupyterlab --ip=0.0.0.0 --port=8888 --no-browser --allow-root --ServerApp.root_dir="$PWD/Notebooks"
