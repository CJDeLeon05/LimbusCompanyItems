using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LimbusCompanyItems
{
    /// <summary>
    /// The Pink Shoes wearer's own screen while they are charmed (have a sweetheart): the game's own vignette, tinted
    /// pink and beating like a heart, and small pink hearts drifting up and fading out round the screen's edges.
    /// Nobody else sees it. It fades in when the charm starts and out when it ends or the shoes come off.
    /// The game's Love Potion has no screen effect of its own (only its pink chat), so the vignette is the one the game
    /// uses for hurt and poison (PostProcessing.VignetteOverride); the hearts sit in the HUD under MenuHolder, so they
    /// draw below the game's cursor and never catch a click.
    /// </summary>
    internal class LoveScreen : MonoBehaviour
    {
        static LoveScreen inst;
        float wantUntil;            // charmed while Time.time < this (the shoes tick it every frame)
        float level;                // 0..1, eased

        RectTransform layer;
        static Sprite heart;
        readonly List<Heart> hearts = new List<Heart>();
        float spawnIn;

        class Heart { public RectTransform rt; public Image img; public float age, life, size, sway, phase; public Vector2 from; }

        /// <summary>Call every frame from the wearer's own game while they are charmed.</summary>
        internal static void Charmed()
        {
            if (!Plugin.PinkScreen.Value) return;
            if (!inst) inst = new GameObject("PinkShoesLoveScreen").AddComponent<LoveScreen>();
            inst.wantUntil = Time.time + 0.25f;
        }

        void Update()
        {
            bool want = Time.time < wantUntil && Plugin.PinkScreen.Value;
            level = Mathf.MoveTowards(level, want ? 1f : 0f, Time.deltaTime / (want ? 1.2f : 0.8f));
            float k = Mathf.Clamp01(Plugin.PinkScreenIntensity.Value);

            // the vignette: a slow heartbeat, lub-dub, about 70 a minute
            if (level > 0f && PostProcessing.Instance)
            {
                float t = Time.time * 70f / 60f % 1f;
                float beat = Mathf.Exp(-Mathf.Pow((t - 0.05f) / 0.05f, 2f)) + 0.6f * Mathf.Exp(-Mathf.Pow((t - 0.25f) / 0.05f, 2f));
                float strength = level * k * (0.35f + 0.15f * beat);
                PostProcessing.Instance.VignetteOverride(new Color(1f, 0.35f, 0.65f), strength, 0.55f, 6f, 2f, 0.1f, gameObject, 60);
            }

            // the hearts
            if (!Attach()) return;
            if (level > 0.3f && k > 0f)
            {
                spawnIn -= Time.deltaTime * k;
                if (spawnIn <= 0f) { spawnIn = Random.Range(0.18f, 0.4f); Spawn(); }
            }
            Rect r = layer.rect;
            for (int i = hearts.Count - 1; i >= 0; i--)
            {
                var h = hearts[i];
                h.age += Time.deltaTime;
                float u = h.age / h.life;
                if (u >= 1f || !h.rt) { if (h.rt) Destroy(h.rt.gameObject); hearts.RemoveAt(i); continue; }
                h.rt.anchoredPosition = h.from + new Vector2(Mathf.Sin(h.phase + h.age * 2.2f) * h.sway, u * r.height * 0.22f);
                float fade = Mathf.Min(1f, u * 5f) * (1f - u) * (1f - u);
                h.img.color = new Color(1f, 0.45f, 0.72f, 0.75f * fade * Mathf.Max(level, 0.2f));
                h.rt.localScale = Vector3.one * (0.85f + 0.15f * Mathf.Sin(h.age * 7.3f));
            }
            if (level <= 0f && hearts.Count == 0 && Time.time > wantUntil + 2f) { Destroy(layer ? layer.gameObject : null); Destroy(gameObject); inst = null; }
        }

        /// <summary>A full-screen layer in the HUD, under MenuHolder (below the cursor), that never takes input.</summary>
        bool Attach()
        {
            if (layer) return true;
            RectTransform hud = HUDCanvas.instance ? HUDCanvas.instance.rect : null;
            if (!hud) return false;
            Transform parent = MenuHolder.instance && MenuHolder.instance.transform.IsChildOf(hud.root) ? MenuHolder.instance.transform : hud;
            var go = new GameObject("PinkShoesHearts", typeof(RectTransform));
            layer = (RectTransform)go.transform;
            layer.SetParent(parent, false);
            layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one; layer.offsetMin = layer.offsetMax = Vector2.zero;
            layer.SetAsFirstSibling();                                  // under the game's own menu pages
            var cg = go.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.interactable = false;
            return true;
        }

        void Spawn()
        {
            Rect r = layer.rect;
            if (r.width < 1f) return;
            // round the edges: a band on the left, right or bottom
            float x, y;
            int side = Random.Range(0, 3);
            if (side == 0) { x = Random.Range(0.02f, 0.14f); y = Random.Range(0.05f, 0.8f); }
            else if (side == 1) { x = Random.Range(0.86f, 0.98f); y = Random.Range(0.05f, 0.8f); }
            else { x = Random.Range(0.05f, 0.95f); y = Random.Range(0.0f, 0.12f); }
            var go = new GameObject("heart", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(layer, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
            float size = Random.Range(0.025f, 0.05f) * r.height;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>(); img.sprite = HeartSprite(); img.raycastTarget = false; img.color = Color.clear;
            var h = new Heart { rt = rt, img = img, life = Random.Range(2.2f, 3.4f), size = size, sway = Random.Range(6f, 18f), phase = Random.Range(0f, 6f),
                                from = new Vector2(x * r.width, y * r.height) };
            rt.anchoredPosition = h.from;
            hearts.Add(h);
        }

        /// <summary>A soft-edged heart, drawn once.</summary>
        static Sprite HeartSprite()
        {
            if (heart) return heart;
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float x = (i + 0.5f) / N * 2.6f - 1.3f, y = (j + 0.5f) / N * 2.6f - 1.2f;
                    float a = x * x + y * y - 1f;
                    float f = a * a * a - x * x * y * y * y;                 // the classic heart curve: inside where f < 0
                    float alpha = Mathf.Clamp01(-f * 18f);
                    px[j * N + i] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            heart = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
            return heart;
        }
    }
}
