using System;
using System.Collections.Generic;
using PD.Core;
using PD.Core.Rules;

namespace PD.Save
{
    /// <summary>버전 k의 저장(JSON 값)을 k + 1의 모양으로 고친다. 받은 값을 고쳐 돌려주거나 새 값을 돌려준다. 못 고치면 null.</summary>
    public delegate JsNode SaveMigration(JsNode save);

    /// <summary>
    /// 저장의 버전을 올리는 일 (Direction/08 1장: "저장에 버전 번호를 두고, 버전이 오르면 옮기는 코드를 거친다").
    /// 저장을 읽을 때 <see cref="GameRules.LoadSave(RulesDb, JsNode, IRandom)"/>보다 먼저 거친다: 버전 k(1 이상의 정수)가 지금보다 낮으면
    /// k → k + 1 → … 의 차례로 <see cref="SaveMigrations.Steps"/>를 부르고 <c>v</c>를 하나씩 올린다.
    /// 지금 버전보다 높거나, 1보다 낮거나, 수가 아니면 손대지 않는다 (그런 저장은 LoadSave가 null로 돌린다. HTML과 같다).
    /// </summary>
    public sealed class SaveMigrator
    {
        readonly Dictionary<int, SaveMigration> _steps;

        /// <summary>올릴 목표 버전 (보통 <see cref="RulesDb.SaveVersion"/>).</summary>
        public readonly double Current;

        public SaveMigrator(double current, IDictionary<int, SaveMigration> steps)
        {
            Current = current;
            _steps = new Dictionary<int, SaveMigration>(steps ?? new Dictionary<int, SaveMigration>());
        }

        /// <summary>지금 게임의 버전과 옮기는 코드.</summary>
        public static SaveMigrator Default
        {
            get { return new SaveMigrator(RulesDb.SaveVersion, SaveMigrations.Steps); }
        }

        /// <summary>
        /// 옮긴 저장. 옮길 것이 없으면 받은 값 그대로(<paramref name="applied"/> 0). 옮기다 막히면(이을 코드가 없거나, 정수가 아닌 버전, 코드가 null) null.
        /// 받은 값은 고치지 않는다 (베낀 것을 고친다).
        /// </summary>
        public JsNode Migrate(JsNode save, out int applied)
        {
            applied = 0;
            if (save == null || !save.IsObject) return save;
            double v = save.Get("v").ToNumber();
            if (!(v >= 1) || !(v < Current)) return save;
            if (v != Math.Floor(v)) return null;
            JsNode s = save.JsonClone();
            for (int k = (int)v; k < Current; k++)
            {
                SaveMigration step;
                if (!_steps.TryGetValue(k, out step)) return null;
                s = step(s);
                if (s == null || !s.IsObject) return null;
                s.Set("v", JsNode.Num(k + 1));
                applied++;
            }
            return s;
        }
    }

    /// <summary>
    /// 버전마다 옮기는 코드. 지금 저장의 버전은 1뿐이라 비어 있다 (HTML <c>rules.js</c>의 <c>SAVE_VERSION</c> 1).
    /// 저장의 모양을 바꿀 때: <see cref="RulesDb.SaveVersion"/>를 올리고, 여기에 <c>{ 옛 버전, 고치는 함수 }</c>를 더하고,
    /// 그 버전의 예전 저장을 Tests에 두어 옮긴 결과를 확인한다. HTML 쪽 <c>loadSave</c>가 옮기는 코드를 가지면 같은 일을 하게 한다.
    /// </summary>
    public static class SaveMigrations
    {
        public static readonly Dictionary<int, SaveMigration> Steps = new Dictionary<int, SaveMigration>();
    }
}
