using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace PD.Tests
{
    /// <summary>
    /// U4-f4a: 인벤토리 (장비·상자 탭, 정렬, 걸러 보기, 장비 상세의 잠금·팔기·팔 수, 상자 열기와 결과, 상자 확률, 자동 판매, 일괄 판매).
    /// <see cref="PD.Game.MetaSession"/>의 인벤토리와 <see cref="PD.Game.InvView"/>, <see cref="PD.Game.MetaInvPops"/>.
    /// 기준은 Tests/Golden/u4f4_inv.json (Tools/golden/make_u4f4.js: 상자를 열 때 Math.random을 씨앗 있는 난수로 바꿔 누르고 씨앗을 적었다).
    /// 견주는 방법은 <see cref="U4f2MetaTests"/>와 같다 (팝업은 장비 머리, 고르기, 팔 수까지).
    /// </summary>
    public class U4f4InvTests
    {
        static JObject _g;

        [Test]
        public void InventorySameAsHtml()
        {
            if (_g == null) _g = TestPaths.Golden("u4f4_inv.json");
            U4f2MetaTests.RunGolden(_g, 600);
        }
    }
}
