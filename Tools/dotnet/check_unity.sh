#!/usr/bin/env bash
# 유니티를 켜지 않고 PD.Game 전체(UnityEngine을 쓰는 Unity/ 포함)와 에디터 메뉴(Assets/_Project/Editor)가 컴파일되는지 본다.
#   쓰는 법 (어디서든): Tools/dotnet/check_unity.sh
# UnityEngine과 UnityEditor는 UnityCheck/UnityStubs(유니티 6000.3.29f1 참고 소스의 이름과 모양을 옮긴 빈 껍데기)다.
# 그래서 이것이 통과해도 유니티에서의 컴파일과 동작은 유니티에서 확인한다 (Test Runner, 메뉴 PD/Build Scenes, 플레이).
# 필요한 것: .NET SDK 8 이상, curl, unzip (fetch_deps.sh).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
"$here/fetch_deps.sh"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
dotnet build "$here/UnityCheck/PD.EditorScripts/PD.EditorScripts.csproj" -c Release -nologo -v q -warnaserror
echo "PD.Game(Unity/ 포함)과 에디터 메뉴: 컴파일 됨 (UnityStubs)"
