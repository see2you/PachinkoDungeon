using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PD.Game
{
    /// <summary>
    /// 던전 캔버스의 한 층을 세계의 메시로 그린다 (session이 적은 <see cref="CanvasRec"/>을 <see cref="SceneMesh"/>가 삼각형으로 바꾼 것).
    /// 층 1 = 장면의 바닥 (벽, 타일 판, 횃불, 기운, 테두리, 그림자, 등급 고리와 빛): 스프라이트 뒤 (sortingOrder −100). 맨 밑은 캔버스 바탕 그라데이션의 장면 자리.
    /// 층 2 = 장면 위 (컷인의 띠, 얼굴, 테두리): 스프라이트 앞 (sortingOrder 200). 글(층 0)은 UI가 그린다.
    /// 섞는 법(보통·lighter)과 그림이 같은 것끼리 한 덩이(submesh)로, 차례대로 그린다. 재질은 Resources/PD_VertexColor.shader(꼭짓점 색 × 그림, _DstBlend로 섞는 법).
    /// 그림: 흰 그림, 그림자(sprites/shadow.png, 가장 가까운 화소), 빛 알갱이와 속성 문양(<see cref="FxSprites"/>가 HTML과 같은 모양으로 만든 것), 캐릭터 그림(<see cref="ArtSprite"/>).
    /// 색은 sRGB라 프로젝트가 Linear면 바꿔 넣는다. 안티에일리어싱은 없다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DungeonMeshLayer : MonoBehaviour
    {
        /// <summary>판 좌표 → 세계 좌표 (CombatStage와 같은 것).</summary>
        public Func<double, double, Vector3> DesignToWorld = (x, y) => Vector3.zero;
        /// <summary>판 좌표 1의 화면 화소 (shadowBlur를 판 좌표로 바꾼다).</summary>
        public double DevicePerUnit = 2;
        /// <summary>캐릭터 그림 ('art|id|…'): 대기 칸. 없으면 그리지 않는다.</summary>
        public Func<string, Sprite> ArtSprite;
        /// <summary>캐릭터 그림 화소 하나의 판 길이 (Art.draw의 배율 1에서). CombatStage의 가정: 키 2.4(240 화소) = 설계 단위 335.</summary>
        public double ArtUnitPerPx = 335.0 / 240;

        readonly SceneMesh _scene = new SceneMesh();
        readonly List<Vector3> _pos = new List<Vector3>();
        readonly List<Color> _col = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<List<int>> _sub = new List<List<int>>();
        readonly List<Material> _mats = new List<Material>();
        readonly Dictionary<string, Material> _matOf = new Dictionary<string, Material>(StringComparer.Ordinal);
        readonly Dictionary<string, Texture2D> _texOf = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        Mesh _mesh;
        MeshRenderer _renderer;
        Material _base;
        Texture2D _white;
        bool _linear, _baseGradient;
        int _layer = 1;

        void Awake()
        {
            _mesh = new Mesh { name = "DungeonLayer" };
            _mesh.MarkDynamic();
            _mesh.indexFormat = IndexFormat.UInt32;
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Shader sh = Resources.Load<Shader>("PD_VertexColor");
            if (sh != null) _base = new Material(sh);
            else
            {
                Debug.LogWarning("[PD] PD_VertexColor 셰이더가 없어 스프라이트 재질로 그린다 (lighter 섞기는 보통 섞기가 된다)");
                var probe = new GameObject("probe");
                _base = new Material(probe.AddComponent<SpriteRenderer>().sharedMaterial);
                Destroy(probe);
            }
            _white = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var w = new Color32[16];
            for (int i = 0; i < 16; i++) w[i] = new Color32(255, 255, 255, 255);
            _white.SetPixels32(w);
            _white.Apply();
            _texOf[""] = _white;
            _texOf["img:shadow"] = ShadowTexture();
            _scene.ArtOf = ArtFrameOf;
        }

        /// <summary>그릴 층(1 바닥, 2 장면 위), 그리는 차례(sortingOrder), 바탕 그라데이션을 깔지.</summary>
        public void Init(int layer, int sortingOrder, bool baseGradient)
        {
            _layer = layer;
            _renderer.sortingOrder = sortingOrder;
            _baseGradient = baseGradient;
        }

        /// <summary>HTML sprites/shadow.png (DungeonSession.ShadowPixels: 색 (20, 16, 28), 알파 70·105). 위가 0인 줄을 아래부터 넣는다.</summary>
        static Texture2D ShadowTexture()
        {
            var t = new Texture2D(28, 10, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "shadow" };
            var px = new Color32[28 * 10];
            for (int y = 0; y < 10; y++)
                for (int x = 0; x < 28; x++)
                {
                    char c = DungeonSession.ShadowPixels[y][x];
                    byte a = c == 'a' ? (byte)70 : c == 'b' ? (byte)105 : (byte)0;
                    px[(9 - y) * 28 + x] = new Color32(20, 16, 28, a);
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        ArtFrame? ArtFrameOf(string id)
        {
            Sprite sp = ArtSprite != null ? ArtSprite(id) : null;
            if (sp == null) return null;
            Rect r = sp.rect;
            return new ArtFrame { W = r.width, H = r.height, PivotX = sp.pivot.x, PivotY = r.height - sp.pivot.y, UnitPerPx = ArtUnitPerPx };
        }

        Texture2D TextureOf(string key, out Rect uvRect)
        {
            uvRect = new Rect(0, 0, 1, 1);
            if (key.StartsWith("art:", StringComparison.Ordinal))
            {
                Sprite sp = ArtSprite != null ? ArtSprite(key.Substring(4)) : null;
                if (sp == null || sp.texture == null) return null;
                Rect r = sp.textureRect;
                float tw = sp.texture.width, th = sp.texture.height;
                uvRect = new Rect(r.x / tw, r.y / th, r.width / tw, r.height / th);
                return sp.texture;
            }
            Texture2D t;
            if (_texOf.TryGetValue(key, out t)) return t;
            int w, h;
            byte[] px = FxSprites.Bitmap(key, out w, out h);
            if (px == null) { _texOf[key] = null; return null; }
            t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = key };
            var c = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4;
                    c[(h - 1 - y) * w + x] = new Color32(px[i], px[i + 1], px[i + 2], px[i + 3]);
                }
            t.SetPixels32(c);
            t.Apply();
            _texOf[key] = t;
            return t;
        }

        Material MaterialOf(bool add, Texture tex)
        {
            string k = (add ? "+" : "=") + tex.GetInstanceID();
            Material m;
            if (_matOf.TryGetValue(k, out m)) return m;
            m = new Material(_base) { name = "DungeonLayer" + k, mainTexture = tex };
            m.SetFloat("_DstBlend", add ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);   // canvas 'lighter': 더한다
            _matOf[k] = m;
            return m;
        }

        /// <summary>이번 프레임의 그리기 (session.Canvas.Cmds에서 이 층).</summary>
        public void Show(List<CanvasCmd> cmds)
        {
            _scene.DevicePerUnit = DevicePerUnit;
            _scene.Build(cmds, _layer);
            _pos.Clear();
            _col.Clear();
            _uv.Clear();
            foreach (List<int> l in _sub) l.Clear();
            _mats.Clear();
            int used = 0;
            if (_baseGradient)
            {
                // 바탕: 캔버스의 세로 그라데이션 (y 13에서 --cave-2, 661에서 --cave)의 장면 자리
                List<int> tri = Sub(used++);
                _mats.Add(MaterialOf(false, _white));
                Color top = Lerp(0x22, 0x30, 0x6a, 0x12, 0x1a, 0x3a, (206 - 13) / 648.0), bottom = Lerp(0x22, 0x30, 0x6a, 0x12, 0x1a, 0x3a, (522 - 13) / 648.0);
                int i = _pos.Count;
                _pos.Add(DesignToWorld(13, 206)); _pos.Add(DesignToWorld(419, 206)); _pos.Add(DesignToWorld(419, 522)); _pos.Add(DesignToWorld(13, 522));
                _col.Add(top); _col.Add(top); _col.Add(bottom); _col.Add(bottom);
                for (int k = 0; k < 4; k++) _uv.Add(new Vector2(0.5f, 0.5f));
                tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
            }
            foreach (SceneMesh.Run run in _scene.Runs)
            {
                Rect uvr;
                Texture2D tex = TextureOf(run.Tex, out uvr);
                if (tex == null) continue;
                List<int> tri = Sub(used++);
                _mats.Add(MaterialOf(run.Add, tex));
                foreach (SceneMesh.Vtx v in run.Tris)
                {
                    tri.Add(_pos.Count);
                    _pos.Add(DesignToWorld(v.X, v.Y));
                    _col.Add(Col(v.R, v.G, v.B, v.A));
                    _uv.Add(new Vector2(uvr.x + v.U * uvr.width, uvr.y + (1 - v.V) * uvr.height));
                }
            }
            _mesh.Clear();
            _mesh.SetVertices(_pos);
            _mesh.SetColors(_col);
            _mesh.SetUVs(0, _uv);
            _mesh.subMeshCount = used;
            for (int s = 0; s < used; s++) _mesh.SetTriangles(_sub[s], s);
            _mesh.RecalculateBounds();
            _renderer.sharedMaterials = _mats.ToArray();
        }

        List<int> Sub(int i)
        {
            while (_sub.Count <= i) _sub.Add(new List<int>());
            return _sub[i];
        }

        Color Lerp(int r0, int g0, int b0, int r1, int g1, int b1, double k)
        {
            return Col((float)((r0 + (r1 - r0) * k) / 255), (float)((g0 + (g1 - g0) * k) / 255), (float)((b0 + (b1 - b0) * k) / 255), 1);
        }

        Color Col(float r, float g, float b, float a)
        {
            if (!_linear) return new Color(r, g, b, a);
            return new Color(Mathf.GammaToLinearSpace(r), Mathf.GammaToLinearSpace(g), Mathf.GammaToLinearSpace(b), a);
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            foreach (var kv in _texOf) if (kv.Value != null) Destroy(kv.Value);
            foreach (var kv in _matOf) if (kv.Value != null) Destroy(kv.Value);
            if (_base != null) Destroy(_base);
        }
    }
}
