#!/usr/bin/env bash
# 유니티 밖에서 PD.Core, PD.Data, PD.Save, PD.Game의 Boot/·Model/을 컴파일하고 EditMode 테스트(Assets/_Project/Tests/EditMode)를 돌린다.
#   쓰는 법 (어디서든): Tools/dotnet/test.sh            모두
#                       Tools/dotnet/test.sh --where "class == PD.Tests.U2aTableTests"
# 필요한 것: .NET SDK 8 이상, curl, unzip. 실패한 테스트가 있으면 0이 아닌 코드로 끝난다.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
"$here/fetch_deps.sh"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
dotnet build "$here/PD.TestRunner/PD.TestRunner.csproj" -c Release -nologo -v q -warnaserror
# PD.Game의 Unity/와 에디터 메뉴는 유니티 API의 빈 껍데기(UnityCheck/UnityStubs)로 컴파일만 본다 (check_unity.sh와 같다)
dotnet build "$here/UnityCheck/PD.EditorScripts/PD.EditorScripts.csproj" -c Release -nologo -v q -warnaserror
dotnet "$here/PD.TestRunner/bin/Release/net8.0/PD.TestRunner.dll" "$@"
