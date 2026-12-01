#!/bin/bash
# Spike: builds the rive_stride shared library with rive-runtime's own build (premake5 + clang).
#
#   RIVE_RUNTIME_DIR  a rive-runtime checkout; cloned at $RIVE_TAG next to this script when unset.
#   extra arguments go to build_rive.sh (e.g. "clean").
#
# Output: out/release/librive_stride.so (Linux) or out/release/rive_stride.dll (Windows).
set -e
set -o pipefail

HERE=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
RIVE_TAG=${RIVE_TAG:-runtime-v0.1.844}
export RIVE_RUNTIME_DIR=${RIVE_RUNTIME_DIR:-$HERE/rive-runtime}

if [ ! -d "$RIVE_RUNTIME_DIR" ]; then
    git clone --depth 1 --branch "$RIVE_TAG" https://github.com/rive-app/rive-runtime.git "$RIVE_RUNTIME_DIR"
fi
git -C "$RIVE_RUNTIME_DIR" log -1 --format='rive-runtime %H %cd'

# Text and layout; no audio, scripting or canvas (Ore).
export RIVE_PREMAKE_ARGS="--with_rive_text --with_rive_layout --with_vulkan"
case "$(uname -s)" in
    MINGW*|MSYS*) ;; # clang-cl rejects -fPIC
    *) RIVE_PREMAKE_ARGS="$RIVE_PREMAKE_ARGS --with-pic" ;; # the static libraries go into a shared one
esac

cd "$HERE"
"$RIVE_RUNTIME_DIR/build/build_rive.sh" release "$@"
