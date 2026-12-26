#!/usr/bin/env bash
# Packs Tessera, then uses its template package as a user of the stride command line does, from packages only and outside
# this folder: adds it, makes games from "Top-down town (Tessera)", puts the asset packs in games, builds them, and removes
# it. Prints TESSERA-TEMPLATES-CHECK OK and exits with 0, or says what failed and exits with 1. Runs on Linux and macOS.
#
# It removes Tessera's packages from NuGet's global packages folder, before and after. It reads nothing of the user's NuGet
# configuration: one with a source that holds the template package would show it as installed at any time.
#
# STRIDE_FEED: the folder of the Stride packages to build against; by default the packages of the engine build of the
# checkout Tessera sits in (nuget.config's stride-dev source).
# STRIDE_CLI: the stride.dll to run; by default the one built in that checkout (sources/launcher/Stride.Cli).
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
tessera=$(cd "$here/../.." && pwd)
stride_feed=${STRIDE_FEED:-$tessera/../../bin/packages}
stride_cli=${STRIDE_CLI:-$tessera/../../sources/launcher/Stride.Cli/bin/Debug/net10.0/stride.dll}
if [ ! -d "$stride_feed" ]; then
    echo "TESSERA-TEMPLATES-CHECK FAILED: no Stride packages in $stride_feed (build the engine's packages, or set STRIDE_FEED)"
    exit 1
fi
if [ ! -f "$stride_cli" ]; then
    echo "TESSERA-TEMPLATES-CHECK FAILED: no stride command line at $stride_cli (build sources/launcher/Stride.Cli, or set STRIDE_CLI)"
    exit 1
fi
stride_feed=$(cd "$stride_feed" && pwd)
stride_cli=$(cd "$(dirname "$stride_cli")" && pwd)/$(basename "$stride_cli")
case "$(uname)" in
    Linux) host=Linux ;;
    Darwin) host=macOS ;;
    *) echo "TESSERA-TEMPLATES-CHECK FAILED: it runs on Linux and macOS only"; exit 1 ;;
esac

work=$(mktemp -d "${TMPDIR:-/tmp}/tessera-templates-check-XXXXXX")
log=$work/check.log
output=$work/output.txt
fail() {
    echo "TESSERA-TEMPLATES-CHECK FAILED: $1 (log: $log)"
    tail -n 40 "$log" || true
    exit 1
}

# run <expected exit code> <what> <command...>: runs a command in the current folder, keeps what it writes in $output and
# in the log, and fails when it ends with another code
run() {
    local expected=$1 what=$2 code=0
    shift 2
    printf '\n$ (cd %s) %s\n' "$PWD" "$*" >> "$log"
    "$@" > "$output" 2>&1 < /dev/null || code=$?
    cat "$output" >> "$log"
    echo "[exit $code]" >> "$log"
    [ "$code" -eq "$expected" ] || fail "$what: exit code $code, $expected expected"
}
stride() {
    dotnet "$stride_cli" "$@"
}
says() {
    grep -qF -- "$1" "$output" || fail "$2: the output does not say '$1'"
}
says_not() {
    ! grep -qF -- "$1" "$output" || fail "$2: the output says '$1'"
}
is_file() {
    [ -f "$1" ] || fail "$2: no file $1"
}
# add_root_assets <game> <asset...>: adds assets, by their path without extension, to the root assets of a game. A build
# compiles only what the start scene and the root assets reach, so the assets of a pack that was just added are left out.
add_root_assets() {
    local game=$1 asset line id
    local package=$game.Game/$game.Game.sdpkg
    shift
    grep -qxF 'RootAssets:' "$package" || echo 'RootAssets:' >> "$package"
    for asset in "$@"; do
        id=
        while IFS= read -r line; do
            case $line in 'Id: '*) id=${line#Id: }; break ;; esac
        done < "$(ls "$game.Game/Assets/$asset".*)"
        echo "    - $id:/$game/$asset" >> "$package"
    done
}
# built_assets <what> <asset...>: fails when an asset is not in the bundle of the game of the current folder
built_assets() {
    local what=$1 asset
    shift
    for asset in "$@"; do
        grep -qaF "$asset" "Bin/$host/Debug/data/db/bundles/default.bundle" || fail "$what: $asset is not in the game's bundle"
    done
}
# The state of every file of a folder
files_of() {
    (cd "$1" && find . -type f -print0 | sort -z | xargs -0 cksum)
}
global_packages=$(dotnet nuget locals global-packages --list)
global_packages=${global_packages#global-packages: }
forget_tessera() {
    rm -rf "$global_packages"/colorrise.tessera "$global_packages"/colorrise.tessera.*
}
# nuget_config <file> <folder of Tessera's packages, or nothing>
nuget_config() {
    local source='' mapping=''
    if [ -n "$2" ]; then
        source="<add key=\"tessera\" value=\"$2\" />"
        mapping='<packageSource key="tessera"><package pattern="ColorRise.Tessera" /><package pattern="ColorRise.Tessera.*" /></packageSource>'
    fi
    cat > "$1" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="stride-dev" value="$stride_feed" />
    $source
  </packageSources>
  <packageSourceMapping>
    <clear />
    <packageSource key="nuget.org">
      <package pattern="*" />
      <package pattern="Stride.GNU.*" />
      <package pattern="Stride.Mono.*" />
      <package pattern="Stride.Dependencies.*" />
    </packageSource>
    <packageSource key="stride-dev">
      <package pattern="Stride" />
      <package pattern="Stride.*" />
    </packageSource>
    $mapping
  </packageSourceMapping>
</configuration>
EOF
}

project=$tessera/src/ColorRise.Tessera/ColorRise.Tessera.csproj
stride_version=$(dotnet msbuild "$project" -getProperty:TesseraStrideVersion)
tessera_version=$(dotnet msbuild "$project" -getProperty:Version)
templates=ColorRise.Tessera.Templates

echo "Packing Tessera $tessera_version against Stride $stride_version"
run 0 "dotnet pack" dotnet pack "$tessera/ColorRise.Tessera.slnx"
forget_tessera
trap forget_tessera EXIT

echo "Working in $work"
mkdir -p "$work/feed" "$work/templates" "$work/games" "$work/nofeed" "$work/home/.nuget/NuGet"
cp "$tessera/bin/packages/ColorRise.Tessera"*".$tessera_version.nupkg" "$work/feed/"
mv "$work/feed/$templates.$tessera_version.nupkg" "$work/templates/"
cp "$tessera/global.json" "$work/"
nuget_config "$work/nuget.config" "$work/feed"
nuget_config "$work/nofeed/nuget.config" ""
# A home of its own for what follows, with the packages the user has already
nuget_config "$work/home/.nuget/NuGet/NuGet.Config" ""
export NUGET_PACKAGES=$global_packages HOME=$work/home

echo "The generator builds a game from the template"
cd "$work"
run 0 "the generator's check" dotnet pack "$tessera/templates/$templates/$templates.csproj" -p:StrideVerifyTemplates=true "-p:StrideVerifyTemplatesPath=$work/verify/" -o "$work/verify-out"
says "built TemplateCheck.Game" "the generator's check"
# Its build put Tessera's packages in the global packages folder
forget_tessera

echo "Adding the template package"
run 0 "stride template list" stride template list
says_not "$templates" "stride template list before the package is added"
run 0 "stride template add" stride template add "$work/templates/$templates.$tessera_version.nupkg" --yes
run 0 "stride template list" stride template list
says "$templates" "stride template list"
says "$tessera_version" "stride template list"
run 0 "stride new list" stride new list --version "$stride_version"
for name in tessera-topdown tessera-pack-town tessera-pack-people; do
    says "$name" "stride new list"
done

# Before the games below, whose builds do the same
echo "A game without Tessera's packages on any source"
cd "$work/nofeed"
run 0 "the game Lost" stride new tessera-topdown -n Lost --version "$stride_version"
run 1 "the restore of Lost" dotnet restore Lost/Lost.Game
says "ColorRise.Tessera" "the restore of Lost"

echo "A game from the template"
cd "$work/games"
run 0 "the game Foo" stride new tessera-topdown -n Foo --version "$stride_version"
run 0 "the build of Foo" dotnet build "Foo/Foo.$host"
[ -n "$(ls -A "Foo/Bin/$host/Debug/data" 2>/dev/null)" ] || fail "the build of Foo: no assets in Foo/Bin/$host/Debug/data"

echo "A game whose name has a dot"
run 0 "the game Bramble.Town" stride new tessera-topdown -n Bramble.Town --version "$stride_version"
run 0 "the build of Bramble.Town" dotnet build Bramble.Town/Bramble.Town.Game

echo "Tiny Town tiles in the game made from the template, which has that art already"
cd "$work/games/Foo"
run 0 "the pack in Foo" stride new tessera-pack-town
is_file Foo.Game/Assets/TinyTown/Town.sdtileset "the pack in Foo"
[ "$(grep -cF 'Include="ColorRise.Tessera"' Foo.Game/Foo.Game.csproj)" -eq 1 ] || fail "the pack in Foo: not one reference to ColorRise.Tessera in Foo.Game.csproj"
add_root_assets Foo TinyTown/Town
run 0 "the build of Foo with the pack" dotnet build "Foo.$host"
built_assets "the build of Foo with the pack" TinyTown/Town
before=$(files_of .)
run 1 "the pack in Foo a second time" stride new tessera-pack-town
says "Assets/TinyTown/Town.sdtileset" "the pack in Foo a second time"
[ "$before" = "$(files_of .)" ] || fail "the pack in Foo a second time: files changed"

echo "Townspeople in a blank game"
cd "$work/games"
run 0 "the game Blank" stride new stride-game -n Blank --version "$stride_version"
cd Blank
run 0 "the pack in Blank" stride new tessera-pack-people
is_file Blank.Game/Assets/Townspeople/Hero.sdflipbook "the pack in Blank"
grep -qF "Include=\"ColorRise.Tessera\" Version=\"$tessera_version\"" Blank.Game/Blank.Game.csproj || fail "the pack in Blank: no reference to ColorRise.Tessera $tessera_version in Blank.Game.csproj"
people=(Townspeople/People Townspeople/Hero Townspeople/Villager1 Townspeople/Villager2 Townspeople/Villager3)
add_root_assets Blank "${people[@]}"
run 0 "the build of Blank" dotnet build "Blank.$host"
built_assets "the build of Blank" "${people[@]}"

echo "Removing the template package"
cd "$work"
run 0 "stride template remove" stride template remove "$templates" --yes
run 0 "stride template list" stride template list
says_not "$templates" "stride template list after the removal"
run 0 "stride new list" stride new list --version "$stride_version"
says_not "tessera-" "stride new list after the removal"

echo "TESSERA-TEMPLATES-CHECK OK (log: $log)"
