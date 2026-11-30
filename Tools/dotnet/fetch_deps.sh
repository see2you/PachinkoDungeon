#!/usr/bin/env bash
# dotnet 검사에 쓰는 남의 dll 셋을 .deps/에 받는다 (저장소에는 넣지 않는다).
#   nunit.framework.dll, nunitlite.dll : NUnit 3.5.0 (portable). 유니티의 com.unity.ext.nunit과 같은 3.5 판
#   Newtonsoft.Json.dll                : Json.NET 13.0.2 (netstandard2.0). 유니티의 com.unity.nuget.newtonsoft-json과 같은 13 판
# nuget.org가 막힌 곳에서도 되게 GitHub 릴리스에서 받고 SHA-256을 맞춰 본다.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
deps="$here/.deps"
mkdir -p "$deps"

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
  unzip -q -j -o "$tmp/nunit.zip" bin/portable/nunit.framework.dll bin/portable/nunitlite.dll -d "$deps"
fi
if [ ! -f "$deps/Newtonsoft.Json.dll" ]; then
  get https://github.com/JamesNK/Newtonsoft.Json/releases/download/13.0.2/Json130r2.zip \
      29866182faaeac8ab02a2ca6124d8493db145b2a63490408c414b50519901b4f "$tmp/json.zip"
  unzip -q -j -o "$tmp/json.zip" Bin/netstandard2.0/Newtonsoft.Json.dll -d "$deps"
fi
