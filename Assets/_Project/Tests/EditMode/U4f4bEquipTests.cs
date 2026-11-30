using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace PD.Tests
{
    /// <summary>
    /// U4-f4b: 장비 (캐릭터 상세의 장비 칸 → 장비 고르기, 끼우기, 벗기기, 옮겨 끼기, 장비 강화 +20, 인벤토리 장비 상세의 강화).
    /// <see cref="PD.Game.MetaSession"/>의 장비와 <see cref="PD.Game.MetaEquipPops"/>.
    /// 기준은 Tests/Golden/u4f4b_equip.json (Tools/golden/make_u4f4b.js). 견주는 방법은 <see cref="U4f2MetaTests"/>와 같다 (팝업은 고르기의 줄, 강화 버튼까지).
    /// </summary>
    public class U4f4bEquipTests
    {
        static JObject _g;

        [Test]
        public void EquipSameAsHtml()
        {
            if (_g == null) _g = TestPaths.Golden("u4f4b_equip.json");
            U4f2MetaTests.RunGolden(_g, 500);
        }
    }
}
