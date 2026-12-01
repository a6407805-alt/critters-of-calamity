using System.Collections.Generic;
using UnityEngine;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// The illustrated relic cards (Resources/RelicCards/&lt;card id&gt;.png). Cards without art (for example the
    /// Squirrels' Acorn Firestarter) return null, and the game falls back to its drawn text card.
    /// </summary>
    public static class RelicArt
    {
        static readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Material> _tableMats = new Dictionary<string, Material>();

        /// <summary>Width divided by height of the card art (750 x 1050).</summary>
        public const float Aspect = 750f / 1050f;

        public static Texture2D Get(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            if (!_cache.TryGetValue(cardId, out var tex))
            {
                tex = Resources.Load<Texture2D>("RelicCards/" + cardId);
                _cache[cardId] = tex;   // null is cached too, so missing art is only looked up once
            }
            return tex;
        }

        /// <summary>A material showing the card art for a card lying on the 3D table (made once per card).</summary>
        public static Material TableMaterial(string cardId, Material baseLit)
        {
            var tex = Get(cardId);
            if (tex == null || baseLit == null) return null;
            if (_tableMats.TryGetValue(cardId, out var m) && m != null) return m;
            m = new Material(baseLit);
            m.color = Color.white;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            if (m.HasProperty("_EmissionColor"))
            {
                // a little glow of its own so the card reads clearly at the shaded edge of the table
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
                m.SetColor("_EmissionColor", new Color(0.35f, 0.35f, 0.35f));
            }
            _tableMats[cardId] = m;
            return m;
        }
    }
}
