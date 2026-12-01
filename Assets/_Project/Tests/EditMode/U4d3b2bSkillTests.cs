using System;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Data;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U4-d3b2b: 고유 큰 스킬 18 (<see cref="DungeonFx.PlaySkill"/>로 부르는 fx.js의 FX.rain ~ petalbell)과 아군 방패 막('guard'), 미리 그려 두는 그림(창 줄기 lance, 별 star, 방패 막 lens),
    /// 캔버스의 transform·Path2D. 기준은 Tests/Golden/u4d3b2b_skill.json (Tools/golden/make_u4d3b2b.js가 fx.js를 node로 돌린 것). 다시 하는 법은 <see cref="U4d3b2SkillTests"/>와 같다.
    /// </summary>
    public class U4d3b2bSkillTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4d3b2b_skill.json");
                return _g;
            }
        }

        static TableSet Tables
        {
            get
            {
                if (_tables == null) _tables = TableSet.LoadDirectory(TestPaths.DataDir);
                return _tables;
            }
        }

        [Test]
        public void AllBigSkillsPorted()
        {
            var fx = new DungeonFx(FxJson.CfgFromTables(Tables));
            int n = 0;
            foreach (var kv in FxJson.CfgFromTables(Tables).S3Of)
            {
                Assert.IsTrue(fx.HasFx(kv.Value), kv.Key + "의 큰 스킬 " + kv.Value);
                n++;
            }
            Assert.That(n, Is.GreaterThanOrEqualTo(21));
        }

        [Test]
#if UNITY_EDITOR
        [Timeout(600000)]                                          // 유니티 Test Runner의 기본 시간 제한(180초)을 넘지 않게 (TestBudget으로 줄였지만 느린 기기를 위해)
#endif
        public void BigSkillsSameAsHtml()
        {
            U4d3b2SkillTests.SameAsHtml(G, Tables, 108, 11000);
        }

        [Test]
        public void LooksLikeChromium()
        {
            // 지금 평균 ≤ 2.87, 가장 큰 덩이 ≤ 59. 평균은 U4-d3b2a와 같은 까닭 (크롬이 조금 더 밝고 큰 빛 알갱이의 띠). 가장 큰 덩이는 아군 발밑의 문양 고리(runeRing)의
            // 기기 화소 하나보다 가는 선: 크롬은 덮인 만큼 옅게, 메시는 화소를 다 칠하거나 비운다 (2026-12-01 petalbell·sanctum을 나란히 놓고 확인)
            U4d3b2SkillTests.Pixels(G, Tables, 3.0, 64, 12);
        }
    }
}
