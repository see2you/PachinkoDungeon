using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace PD.SpriteArt
{
    [RequireComponent(typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class CombatSpritePlayer : MonoBehaviour
    {
        private readonly List<AsyncOperationHandle> handles = new();
        private readonly Dictionary<string, Sprite[]> sprites = new();
        private SpriteRenderer view;
        private JObject metadata;
        private string action;
        private float[] durations;
        private float elapsed, length, hitTime;
        private bool loop, hitSent;
        private Action onHit;
        private Sprite portrait;
        private Color originalColor;
        private float vanishLeft = -1, vanishLen;
        private bool still;
        private Sprite stillSprite;

        /// <summary>재생 빠르기 (던전의 배속). 0이면 멈춘다 (컷인). 전투 시계와 같은 빠르기로 돌려야 맞는 칸이 피해와 같은 때에 온다.</summary>
        public float Speed = 1f;
        /// <summary>그림을 다 불러왔다.</summary>
        public bool Loaded => metadata != null && sprites.Count > 0;
        /// <summary>지금 동작 (idle, run, attack, die. 숨었으면 null).</summary>
        public string Action => action;
        /// <summary>표(json)의 공격 맞는 때 (초). 몬스터처럼 없으면 0. 대신 그림(<see cref="UseStill"/>)이면 0 (HTML의 그림이 없을 때와 같이 기본 lead).</summary>
        public float AttackHitSec => still ? 0f : (float?)metadata?["timing"]?["attack"]?["hit_sec"] ?? 0f;
        /// <summary>전투 그림을 불러오지 못해 대신 그림(로비의 서 있는 그림 한 장)을 쓰고 있다.</summary>
        public bool IsStill => still;

        // Timing callbacks are presentation hooks; the combat engine owns damage and movement.
        public async Task LoadAsync(string id, bool monster)
        {
            if (metadata != null || handles.Count > 0)
                throw new InvalidOperationException("Use one sprite player per combatant.");
            view = GetComponent<SpriteRenderer>();
            originalColor = view.color;
            var kind = monster ? "monsters" : "characters";
            try
            {
                var json = await Load<TextAsset>(monster ? "combat/monsters/metadata" : $"combat/characters/{id}/metadata");
                var root = JObject.Parse(json.text);
                metadata = monster ? (JObject)root[id] : root;
                if (metadata == null || (string)metadata["id"] != id) throw new InvalidOperationException($"Unknown combat sprite {id}");
                foreach (var anim in ((JObject)metadata["anims"]).Properties())
                {
                    var frames = await Load<IList<Sprite>>($"combat/{kind}/{id}/{anim.Name}");
                    sprites.Add(anim.Name, frames.OrderBy(s => s.name, StringComparer.Ordinal).ToArray());
                    if (sprites[anim.Name].Length != (int)anim.Value["frames"])
                        throw new InvalidOperationException($"Incomplete combat sprite {id}/{anim.Name}");
                }
                PlayIdle();
            }
            catch
            {
                Release();
                throw;
            }
        }

        private async Task<T> Load<T>(string key)
        {
            var handle = Addressables.LoadAssetAsync<T>(key);
            handles.Add(handle);
            // Completion events work on WebGL, where AsyncOperationHandle.Task is unavailable.
            var completion = new TaskCompletionSource<T>();
            handle.Completed += result =>
            {
                if (this == null) completion.TrySetCanceled();
                else if (result.Status == AsyncOperationStatus.Succeeded) completion.TrySetResult(result.Result);
                else completion.TrySetException(new InvalidOperationException("Addressables '" + key + "': " + result.Status
                    + (result.OperationException != null ? " (" + result.OperationException.Message + ")" : ""), result.OperationException));
            };
            return await completion.Task;
        }

        public void PlayIdle() => Play("idle");
        public void PlayRun() => Play("run");
        public void PlayAttack(Action impact = null) => Play("attack", impact);
        public void PlayDeath() => Play("die");

        public void PlayMonsterAttack(float duration, float impactTime, Action impact = null)
        {
            if (duration <= impactTime || impactTime <= 0) throw new ArgumentOutOfRangeException(nameof(impactTime));
            if ((string)metadata?["facing"] != "left") throw new InvalidOperationException("Expected a monster.");
            Play("attack", impact, duration, impactTime);
        }

        private void Play(string name, Action impact = null, float monsterDuration = 0, float monsterImpact = 0)
        {
            if (metadata == null || !sprites.ContainsKey(name)) throw new InvalidOperationException("Unavailable sprite action: " + name);
            var timing = metadata["timing"][name];
            loop = (bool)timing["loop"];
            var frameTimes = timing["frame_sec"];
            if (frameTimes == null)
            {
                if (monsterDuration <= 0) throw new InvalidOperationException("Monster attack timing must come from the combat rules.");
                int hitFrame = (int)timing["hit_frame"], count = sprites[name].Length;
                durations = Enumerable.Range(0, count)
                    .Select(i => i < hitFrame ? monsterImpact / hitFrame : (monsterDuration - monsterImpact) / (count - hitFrame)).ToArray();
                length = monsterDuration;
                hitTime = monsterImpact;
            }
            else
            {
                durations = frameTimes.ToObject<float[]>();
                length = (float)timing["length_sec"];
                hitTime = (float?)timing["hit_sec"] ?? float.PositiveInfinity;
            }
            action = name;
            vanishLeft = -1;
            elapsed = 0;
            hitSent = false;
            onHit = impact;
            view.enabled = true;
            view.color = originalColor;
            view.sprite = sprites[name][0];
        }

        private void Update()
        {
            float dt = Time.deltaTime * Speed;
            if (vanishLeft >= 0)
            {
                vanishLeft -= dt;
                var c = originalColor;
                c.a *= Mathf.Clamp01(vanishLeft / vanishLen);
                view.color = c;
                if (vanishLeft <= 0) { view.enabled = false; action = null; vanishLeft = -1; }
                return;
            }
            if (action == null) return;
            elapsed += dt;
            var frames = sprites[action];
            if (action == "die" && elapsed >= length)
            {
                view.sprite = frames[^1];
                var tint = originalColor;
                var fade = Mathf.Clamp01((elapsed - length) / .3f);
                tint.a *= 1 - fade;
                view.color = tint;
                if (fade >= 1) { view.enabled = false; action = null; }
                return;
            }
            if (loop) elapsed %= length;
            var time = elapsed;
            int index = 0;
            while (index < frames.Length - 1 && time >= durations[index])
                time -= durations[index++];
            view.sprite = frames[index];
            if (!hitSent && elapsed >= hitTime)
            {
                hitSent = true;
                var previous = action;
                var callback = onHit;
                callback?.Invoke();
                if (action != previous || !hitSent) return;
            }
            if (!loop && elapsed >= length) PlayIdle();
        }

        /// <summary>
        /// 정한 칸 하나를 보인다 (U4-d2: 몬스터의 칸은 session이 HTML drawMobCodex대로 정한다). 스스로 돌던 동작은 멈춘다.
        /// </summary>
        public void ShowFrame(string anim, int index)
        {
            if (metadata == null || !sprites.TryGetValue(anim, out var frames) || frames.Length == 0) return;
            action = null;
            vanishLeft = -1;
            view.enabled = true;
            view.sprite = frames[Mathf.Clamp(index, 0, frames.Length - 1)];
        }

        /// <summary>동작의 i번째 칸 (없으면 null).</summary>
        public Sprite Frame(string anim, int index)
        {
            if (metadata == null || !sprites.TryGetValue(anim, out var frames) || frames.Length == 0) return null;
            return frames[Mathf.Clamp(index, 0, frames.Length - 1)];
        }

        /// <summary>색 (곱하기)과 알파를 바로 정한다 (ShowFrame과 같이 쓴다).</summary>
        public void SetTint(Color c)
        {
            if (view != null) view.color = c;
        }

        /// <summary>쓰러지는 그림이 없는 것(몬스터)을 지금 칸에서 흐리며 숨긴다.</summary>
        public void Vanish(float sec = .3f)
        {
            if (view == null || !view.enabled) return;
            vanishLen = Mathf.Max(.01f, sec);
            vanishLeft = vanishLen;
        }

        /// <summary>잠깐 색을 입힌다 (맞았을 때). 다음 동작이 시작되면 원래 색으로 돌아간다.</summary>
        public void Flash(Color tint)
        {
            if (view == null || !view.enabled || vanishLeft >= 0) return;
            view.color = tint;
            CancelInvoke(nameof(Unflash));
            Invoke(nameof(Unflash), .08f);
        }

        private void Unflash()
        {
            if (view != null && vanishLeft < 0 && action != "die") view.color = originalColor;
        }

        /// <summary>
        /// 전투 그림을 불러오지 못했을 때의 대신 그림: 로비와 같은 캐릭터 그림(ArtCatalog, 서 있는 모습 한 장)을 모든 동작의 한 칸으로 쓴다.
        /// 발이 피벗, 높이는 전투 그림의 키(<paramref name="height"/> 세계 단위)에 맞춘다. 동작의 시간은 대기 1초, 공격 0.4초, 쓰러짐 0.8초 (근사).
        /// </summary>
        public void UseStill(string id, Texture2D texture, float height)
        {
            Release();
            if (texture == null) return;
            view = GetComponent<SpriteRenderer>();
            originalColor = view.color;
            float ppu = texture.height / Mathf.Max(0.01f, height);
            stillSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, 0f), ppu, 0, SpriteMeshType.FullRect);
            stillSprite.name = id + "_still";
            var one = new[] { stillSprite };
            foreach (var anim in new[] { "idle", "run", "attack", "die" }) sprites[anim] = one;
            metadata = JObject.Parse("{\"id\":\"" + id + "\",\"timing\":{"
                + "\"idle\":{\"loop\":true,\"frame_sec\":[1],\"length_sec\":1},"
                + "\"run\":{\"loop\":true,\"frame_sec\":[1],\"length_sec\":1},"
                + "\"attack\":{\"loop\":false,\"frame_sec\":[0.4],\"length_sec\":0.4},"
                + "\"die\":{\"loop\":false,\"frame_sec\":[0.8],\"length_sec\":0.8}}}");
            still = true;
            PlayIdle();
        }

        public Sprite GetFacePortrait()
        {
            if (portrait != null) return portrait;
            if (still && stillSprite != null)
            {
                // 로비의 얼굴 칸과 같이 위쪽 가운데를 자른다 (MetaUi.Face: 폭의 1 / 1.9, 위에서 2% 아래부터)
                var tex = stillSprite.texture;
                float side = tex.width / 1.9f, top = tex.height * 0.98f;
                var cut = Rect.MinMaxRect((tex.width - side) / 2f, Mathf.Max(0, top - side), (tex.width + side) / 2f, top);
                portrait = Sprite.Create(tex, cut, new Vector2(.5f, .5f), stillSprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                return portrait;
            }
            var face = metadata?["face_px"];
            if (face == null) return null;
            var idle = sprites["idle"][0];
            var rect = idle.rect;
            var center = rect.min + idle.pivot + new Vector2((float)face["x"], (float)face["y"]);
            float half = (float)face["size"] * .7f;   // 얼굴 높이에 머리카락과 턱 아래를 조금 더 (카드·컷인)
            var crop = Rect.MinMaxRect(Mathf.Max(rect.xMin, center.x - half), Mathf.Max(rect.yMin, center.y - half),
                Mathf.Min(rect.xMax, center.x + half), Mathf.Min(rect.yMax, center.y + half));
            portrait = Sprite.Create(idle.texture, crop, new Vector2(.5f, .5f), idle.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            return portrait;
        }

        public Vector3 WeaponTipWorld()
        {
            var tip = metadata?["weapon_tip_px"];
            if (tip == null) return transform.position;
            var pivotOffset = new Vector3((float)tip["x"] / 100f, (float)tip["y"] / 100f, 0);
            if (view.flipX) pivotOffset.x = -pivotOffset.x;
            if (view.flipY) pivotOffset.y = -pivotOffset.y;
            return transform.TransformPoint(pivotOffset);
        }

        private void Release()
        {
            action = null;
            metadata = null;
            sprites.Clear();
            if (view != null) view.sprite = null;
            if (portrait != null) Destroy(portrait);
            portrait = null;
            if (stillSprite != null) Destroy(stillSprite);
            stillSprite = null;
            still = false;
            foreach (var handle in handles)
                if (handle.IsValid()) Addressables.Release(handle);
            handles.Clear();
        }

        private void OnDestroy() => Release();
    }
}
