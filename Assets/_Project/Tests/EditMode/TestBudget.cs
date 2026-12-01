using System;

namespace PD.Tests
{
    /// <summary>
    /// 무거운 기준 결과 테스트의 몫. 유니티 에디터의 Test Runner는 EditMode 테스트를 메인 스레드에서 돌려, 몇 분 걸리는 테스트가 끝날 때까지 에디터가 멈춘 것처럼 보인다
    /// (2026-12-01 총괄이 맥에서 Run All: SceneSameAsHtml에서 5분 넘게 답이 없었다. dotnet으로도 그 하나가 약 5분, 무거운 여덟이 합쳐 약 12분).
    /// 그래서 에디터에서는 무거운 테스트가 판(경우)의 고른 일부만 보고, 전부는 유니티 밖의 dotnet·Mono(<c>Tools/dotnet/test.sh</c>, <c>test_mono.sh</c>: 유니티와 같은 BCL)가 본다.
    /// 에디터에서도 전부 보려면 유니티를 켜기 전에 환경 변수 <c>PD_TEST_FULL=1</c>.
    /// </summary>
    static class TestBudget
    {
        /// <summary>전부 보는가 (유니티 밖이면 늘, 에디터면 PD_TEST_FULL=1일 때).</summary>
        public static readonly bool Full = ComputeFull();

        static bool ComputeFull()
        {
#if UNITY_EDITOR
            return Environment.GetEnvironmentVariable("PD_TEST_FULL") == "1";
#else
            return true;
#endif
        }

        /// <summary>i번째 판(경우)을 볼까: 전부면 늘, 에디터면 every번째마다 (0, every, 2·every …).</summary>
        public static bool Take(int i, int every)
        {
            return Full || i % every == 0;
        }

        /// <summary>최소 몇 개를 보았어야 하는가: 전부면 full, 에디터면 줄인 몫 (적어도 1).</summary>
        public static int Least(int full, int every)
        {
            return Full ? full : Math.Max(1, full / every);
        }

        /// <summary>테스트가 찍는 줄에 붙이는 말.</summary>
        public static string Note(int every)
        {
            return Note(every + "개마다 하나만 봄");
        }

        public static string Note(string what)
        {
            return Full ? "" : " (에디터: " + what + ". 전부는 Tools/dotnet/test.sh·test_mono.sh 또는 PD_TEST_FULL=1)";
        }
    }
}
