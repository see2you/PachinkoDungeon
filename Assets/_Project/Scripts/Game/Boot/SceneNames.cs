namespace PD.Game
{
    /// <summary>
    /// 장면의 이름 (Direction/08 2장 8번: Boot → Lobby → Dungeon/Pinball. HTML의 인트로 → 로딩 → 로비와 같은 흐름).
    /// 장면 파일은 에디터 메뉴 <c>PD/Build Scenes</c>가 <c>Assets/_Project/Scenes/</c>에 만들고 빌드 설정에 이 차례로 넣는다 (Boot가 0번).
    /// </summary>
    public static class SceneNames
    {
        /// <summary>켜기: 표 고르기와 검사, 저장 읽기 (HTML game.js의 앞머리와 <c>start()</c>).</summary>
        public const string Boot = "Boot";
        /// <summary>판 사이의 화면 (로비, 덱 편성, 캐릭터, 뽑기, 인벤토리).</summary>
        public const string Lobby = "Lobby";
        /// <summary>던전 한 판.</summary>
        public const string Dungeon = "Dungeon";
        /// <summary>핀볼.</summary>
        public const string Pinball = "Pinball";

        /// <summary>빌드 설정의 차례.</summary>
        public static readonly string[] All = { Boot, Lobby, Dungeon, Pinball };
    }
}
