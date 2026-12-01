namespace PD.Game
{
    /// <summary>
    /// 목록을 넘기는 느낌 (2026-12-01 현의 폰 확인, 고칠 것 3: "스크롤을 모바일 게임처럼"). 화면은 <c>Ui.Scroll</c>이 이 값으로 ScrollView를 만들고
    /// 모양은 <c>pd.uss</c>의 <c>.pd-scroll</c>이 정한다. HTML은 브라우저의 기본 스크롤(폰에서는 얇은 막대, 끌어 넘기기)이라 같은 느낌을 낸다.
    /// </summary>
    public static class ScrollFeel
    {
        /// <summary>목록에 붙는 클래스 (pd.uss: 화살표 없음, 가는 막대, 가로 막대 없음).</summary>
        public const string UssClass = "pd-scroll";
        /// <summary>넘기는 동안 붙는 클래스 (막대가 보인다).</summary>
        public const string ShowingClass = "pd-scrolling";
        /// <summary>마지막으로 움직이고 이만큼(ms) 지나면 막대가 흐려진다.</summary>
        public const long ShowMs = 700;
        /// <summary>끝에서 늘어났다 돌아오는 시간 (초. UI Toolkit의 기본값 0.1).</summary>
        public const float Elasticity = 0.1f;
        /// <summary>손을 뗀 뒤 1초에 남는 빠르기의 몫 (UI Toolkit의 기본값 0.135: 폰의 관성 스크롤과 같은 줄어듦).</summary>
        public const float DecelerationRate = 0.135f;
        /// <summary>막대의 굵기 (px, 둥근 끝).</summary>
        public const float BarWidth = 4f;
    }
}
