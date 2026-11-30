using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace PD.Tests
{
    /// <summary>
    /// U4-f3: 뽑기 (1회·N회, 결과, 확률 보기, 교환 티켓). <see cref="PD.Game.MetaSession"/>의 뽑기와 <see cref="PD.Game.GachaView"/>, <see cref="PD.Game.GresView"/>, <see cref="PD.Game.MetaRates"/>.
    /// 기준은 Tests/Golden/u4f3_gacha.json (Tools/golden/make_u4f3.js: 뽑을 때 Math.random을 씨앗 있는 난수로 바꿔 누르고 씨앗을 적었다).
    /// 견주는 방법은 <see cref="U4f2MetaTests"/>와 같다.
    /// </summary>
    public class U4f3GachaTests
    {
        static JObject _g;

        [Test]
        public void GachaSameAsHtml()
        {
            if (_g == null) _g = TestPaths.Golden("u4f3_gacha.json");
            U4f2MetaTests.RunGolden(_g, 500);
        }
    }
}
