using System.Collections.Generic;

namespace PD.Core.Rules
{
    /// <summary>
    /// 저장 하나. HTML <c>rules.js</c>의 <c>newSave()</c>가 만드는 객체와 같은 모양이고, 규칙 함수들이 이것을 고친다.
    /// 사전(캐릭터, 쌓인 장비, 하나씩 둔 장비 등)은 JS 객체의 차례를 지키는 <see cref="JsDict{T}"/>다 (차례가 결과를 바꾸는 곳이 있다).
    /// 읽어 온 저장을 표에 맞추는 일은 <see cref="GameRules.LoadSave(RulesDb, JsNode, IRandom)"/>(HTML <c>loadSave</c>), JSON 글로 쓰는 일과 파일, 버전을 올리는 일은 PD.Save가 한다 (U3).
    /// 지속 콘텐츠의 기록(<c>cc</c>)의 규칙은 U5.
    /// </summary>
    public sealed class SaveState
    {
        public double V = RulesDb.SaveVersion;
        public CurState Cur = new CurState();
        public double BallMult = 1;          // ball_mult: 가진 구슬 한 개의 값 (09 B-4)
        public double FeverLeft;             // fever_left
        public JsDict<OwnedChar> Chars = new JsDict<OwnedChar>();
        public JsDict<double> NewChars = new JsDict<double>();   // new_chars: "새로 얻음" 표시 (값 1)
        public List<string> Deck = new List<string>();           // 자리 1번이 맨 앞
        public bool DeckManual;              // deck_manual
        public StageProgress Stage = new StageProgress();
        public GachaState Gacha = new GachaState();
        public JsDict<double> Flag = new JsDict<double>();
        public SaveSettings Set = new SaveSettings();
        public InventoryState Inv = new InventoryState();
        /// <summary>
        /// cc: 지속 콘텐츠의 기록 (System/10, HTML <c>js/content.js</c>가 모양을 맞춘다). 규칙은 U5에서 옮긴다. 그때까지 읽은 JSON 그대로 담아
        /// 다시 쓴다 (<c>loadSave</c>의 <c>JSON.parse(JSON.stringify(s.cc))</c>). 없으면 null (JSON에 쓰지 않는다).
        /// </summary>
        public JsNode Cc;
    }

    /// <summary>save.cur. 표에 없는 이름(grant_start의 잘못된 재화 등)은 <see cref="Extra"/>에 둔다 (HTML은 객체에 새 칸을 만든다).</summary>
    public sealed class CurState
    {
        public double Gold;
        public double Exp;
        public double Box;                   // 상자 네 종류의 합
        public double Ticket;
        public double Xticket;
        public double Ball;
        public JsDict<double> Extra = new JsDict<double>();

        /// <summary>JS의 <c>save.cur[id]</c>. 없는 칸은 undefined(여기서는 NaN).</summary>
        public double Get(string id)
        {
            switch (id)
            {
                case "gold": return Gold;
                case "exp": return Exp;
                case "box": return Box;
                case "ticket": return Ticket;
                case "xticket": return Xticket;
                case "ball": return Ball;
                default:
                {
                    double v;
                    return Extra.TryGetValue(id, out v) ? v : double.NaN;
                }
            }
        }

        public bool Has(string id)
        {
            return System.Array.IndexOf(RulesDb.CurIds, id) >= 0 || Extra.ContainsKey(id);
        }

        public void Set(string id, double v)
        {
            switch (id)
            {
                case "gold": Gold = v; break;
                case "exp": Exp = v; break;
                case "box": Box = v; break;
                case "ticket": Ticket = v; break;
                case "xticket": Xticket = v; break;
                case "ball": Ball = v; break;
                default: Extra[id] = v; break;
            }
        }
    }

    public sealed class OwnedChar
    {
        public double Enh;
        public double Dupe;
        public JsDict<string> Eq = new JsDict<string>();   // eq[파츠] = uid
    }

    public sealed class StageProgress
    {
        public double ClearId;               // clear_id: 가장 멀리 깬 스테이지 (0이면 아직 없음)
        public double FailCnt;               // fail_cnt: 깨지 못한 판이 이어진 수
    }

    public sealed class GachaState
    {
        public double DrawCnt;               // draw_cnt
        public JsDict<double> Xconv = new JsDict<double>();   // xconv[등급]: 교환 티켓으로 바뀐 중복의 수 (T-1b)
    }

    public sealed class SaveSettings
    {
        public bool Sound = true;
        public double Speed = 1;
        public double Burst = double.NaN;    // newSave가 cfg_pinball.bursts[0]으로 채운다
        public double AutoAdvance;           // auto_advance (0, 1)
        public double ShotMult = 1;          // shot_mult
    }

    /// <summary>save.inv (System/05_인벤토리).</summary>
    public sealed class InventoryState
    {
        public JsDict<double> Boxes = new JsDict<double>();          // 상자 네 종류의 수
        public JsDict<EquipStack> Stacks = new JsDict<EquipStack>(); // 강화하지 않았고 아무도 끼지 않은 장비 (장비 ID → 수)
        public JsDict<EquipItem> Items = new JsDict<EquipItem>();    // 낀 장비와 강화한 장비 (uid → 하나)
        public double Useq;                  // uid의 다음 번호
        public double Seq;                   // 얻은 차례
        public double AutoSell;              // 자동 판매의 등급 (0이면 끔)
        public string Sort = "grade";

        public InventoryState()
        {
            foreach (string b in RulesDb.BoxIds) Boxes[b] = 0;
        }
    }

    public sealed class EquipStack
    {
        public double N;                     // 수
        public double G;                     // 등급 (표에서 빠져도 팔 수 있게)
        public double Lock;
        public double Fresh;                 // 새로 들어옴
        public double Got;                   // 얻은 차례
    }

    public sealed class EquipItem
    {
        public string Id;
        public string Part;
        public double G;
        public double Enh;
        public string By = "";               // 낀 캐릭터 (없으면 "")
        public double Lock;
        public double Got;
    }
}
