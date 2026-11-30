using System.Collections.Generic;
using UnityEngine;

namespace PD.Game
{
    /// <summary>
    /// 화면이 쓰는 그림의 목록. 에디터 메뉴 <c>PD/Build Scenes</c>가 <c>Assets/_Project/Config/ArtCatalog.asset</c>으로 만들고
    /// <c>Assets/_Project/Art/Characters/*.png</c>(메뉴 <c>PD/Import Design Art</c>가 설계도 폴더에서 가져온 것)를 넣는다.
    /// 그림이 없으면 화면은 HTML처럼 고유색의 동그라미를 그린다. 나중에 Addressables(원격 그룹)로 옮긴다.
    /// </summary>
    public sealed class ArtCatalog : ScriptableObject
    {
        [SerializeField] List<Texture2D> characters = new List<Texture2D>();

        public int CharacterCount
        {
            get { return characters.Count; }
        }

        /// <summary>에디터 메뉴가 채운다.</summary>
        public void Set(List<Texture2D> characterTextures)
        {
            characters = new List<Texture2D>(characterTextures);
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
