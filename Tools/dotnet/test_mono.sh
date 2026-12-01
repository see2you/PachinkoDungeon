#!/usr/bin/env bash
# 유니티와 같은 Mono 런타임(BCL)으로 PD.Core, PD.Data, PD.Save, PD.Game의 Boot/·Model/과 EditMode 테스트를 돌린다.
#   쓰는 법 (어디서든): Tools/dotnet/test_mono.sh            모두
#                       Tools/dotnet/test_mono.sh --where "class == PD.Tests.U2aTableTests"
# 왜: .NET 8(test.sh)과 Mono는 BCL이 다르다. 예를 들어 Mono의 double.Parse는 정확히 반올림하지 않아 유니티에서만 틀리는 일이 있었다
#     (2026-11-30, 표의 소수 14개). 유니티 에디터의 Mono와 IL2CPP는 같은 BCL 코드를 쓴다.
# 필요한 것: mono, mcs (우분투: apt-get install mono-runtime mono-mcs libmono-system-numerics4.0-cil libmono-system-runtime-serialization4.0-cil libmono-system-data4.0-cil), curl, unzip.
#   (System.Data가 없으면 Json.NET의 ToObject를 쓰는 테스트 넷이 FileNotFoundException으로 멈춘다)
#   NUnit 3.5와 Json.NET 13.0.2의 net45 판을 GitHub 릴리스에서 받아 .deps/net45/에 둔다 (test.sh와 같은 zip, 같은 SHA-256).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../.." && pwd)"
deps="$here/.deps/net45"
out="$here/.deps/mono"
mkdir -p "$deps" "$out"

sha256() { if command -v sha256sum >/dev/null 2>&1; then sha256sum "$1" | cut -d' ' -f1; else shasum -a 256 "$1" | cut -d' ' -f1; fi; }
get() { # url sha256 out
  curl -sSfL --retry 2 -o "$3" "$1"
  local got; got="$(sha256 "$3")"
  if [ "$got" != "$2" ]; then echo "체크섬이 다르다: $1 ($got)" >&2; exit 1; fi
}
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
if [ ! -f "$deps/nunit.framework.dll" ] || [ ! -f "$deps/nunitlite.dll" ]; then
  get https://github.com/nunit/nunit/releases/download/3.5/NUnit-3.5.0.zip \
      8b59a60cf3c55f78001b0a8aa09d47818206f860e929f696d3d93f33ab1adcd0 "$tmp/nunit.zip"
  unzip -q -j -o "$tmp/nunit.zip" bin/net-4.5/nunit.framework.dll bin/net-4.5/nunitlite.dll -d "$deps"
fi
if [ ! -f "$deps/Newtonsoft.Json.dll" ]; then
  get https://github.com/JamesNK/Newtonsoft.Json/releases/download/13.0.2/Json130r2.zip \
      29866182faaeac8ab02a2ca6124d8493db145b2a63490408c414b50519901b4f "$tmp/json.zip"
  unzip -q -j -o "$tmp/json.zip" Bin/net45/Newtonsoft.Json.dll -d "$deps"
fi

p="$root/Assets/_Project"
mapfile -t srcs < <(find "$p/Scripts/Core" "$p/Scripts/Data" "$p/Scripts/Save" "$p/Scripts/Game/Boot" "$p/Scripts/Game/Model" "$p/Scripts/Game/Release" "$p/Tests/EditMode" -name '*.cs' | sort)
mcs -nologo -langversion:experimental -warnaserror -target:library -out:"$out/PD.All.dll" \
    -r:System.Numerics.dll -r:"$deps/Newtonsoft.Json.dll" -r:"$deps/nunit.framework.dll" "${srcs[@]}"
mcs -nologo -out:"$out/PD.MonoRunner.exe" -r:"$out/PD.All.dll" -r:"$deps/nunitlite.dll" -r:"$deps/nunit.framework.dll" \
    "$here/PD.TestRunner/Program.cs"
cp -f "$deps/"*.dll "$out/"
cd "$root"
LANG=C.UTF-8 mono "$out/PD.MonoRunner.exe" --noresult "$@"
