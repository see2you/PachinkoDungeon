using System.Collections.Generic;
using UnityEngine;

namespace PD.Game
{
    /// <summary>
    /// 화면이 쓰는 그림의 목록. 에디터 메뉴 <c>PD/Build Scenes</c>가 <c>Assets/_Project/Config/ArtCatalog.asset</c>으로 만들고
    /// <c>Assets/_Project/Art/Characters/*.png</c>(메뉴 <c>PD/Import Design Art</c>가 설계도 폴더에서 가져온 것)를 넣는다.
    /// 그림이 없으면 화면은 HTML처럼 고유색의 동그라미를 그린다. 나중에 Addressables(원격 그룹)로 옮긴다.
    /// 핀볼의 사제 배경 컷(<c>Art/UI/PinballBg/frame_001.png</c> ~, U4-c): 인트로와 로딩의 배경이고 나중에 핀볼 판의 배경이다 (HTML sprites/pinball/frame_*.webp).
    /// </summary>
    public sealed class ArtCatalog : ScriptableObject
    {
        [SerializeField] List<Texture2D> characters = new List<Texture2D>();
        [SerializeField] List<Texture2D> pinballBg = new List<Texture2D>();

        public int CharacterCount
        {
            get { return characters.Count; }
        }

        public int PinballBgCount
        {
            get { return pinballBg.Count; }
        }

        /// <summary>에디터 메뉴가 채운다.</summary>
        public void Set(List<Texture2D> characterTextures, List<Texture2D> pinballBgFrames)
        {
            characters = new List<Texture2D>(characterTextures);
            pinballBg = new List<Texture2D>(pinballBgFrames);
        }

        /// <summary>
        /// 핀볼 배경의 k번 컷 (0부터: 파일 <c>frame_{k + 1:000}</c>. HTML <c>pinBg[k]</c>). 가져오지 않았으면 null
        /// (HTML에서 그림을 못 불러온 것과 같다: 그 컷은 건너뛴다).
        /// </summary>
        public Texture2D PinballBg(int k)
        {
            string name = "frame_" + (k + 1).ToString("000", System.Globalization.CultureInfo.InvariantCulture);
            foreach (Texture2D t in pinballBg)
                if (t != null && t.name == name) return t;
            return null;
        }

        /// <summary>캐릭터의 대기 그림 (파일 이름 = 캐릭터 ID). 없으면 null. 그림의 높이(픽셀)가 설계 단위의 키다 (HTML HEIGHT 330 기준).</summary>
        public Texture2D Character(string id)
        {
            foreach (Texture2D t in characters)
                if (t != null && t.name == id) return t;
            return null;
        }
    }
}
