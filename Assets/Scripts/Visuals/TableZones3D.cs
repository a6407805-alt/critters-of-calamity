using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>What a clicked or hovered object on the wooden table ring is.</summary>
    public enum TableZoneKind { ExcavationCard, RelicDeck, BurnedArea, DiscardPile }

    /// <summary>Attached to the cards and piles on the table ring so hovering or clicking them can show details.</summary>
    public class TableObjectRef : MonoBehaviour
    {
        public TableZoneKind Kind;
        public int Index = -1;   // Excavation slot
    }

    /// <summary>
    /// The physical table around the board: the Excavation Area (the faceup relic cards), the Relic Deck next to it,
    /// and, when the Squirrels play, the Burned Area. They sit on the wooden ring past the water, on the far side of
    /// the board, facing the overview camera.
    /// </summary>
    public class TableZones3D
    {
        readonly Transform _parent;
        readonly Func<Color, float, Material> _mat;
        readonly float _k;
        Transform _root;
        Font _font, _inscription;
        Material _stoneMat;
        // the HUD's palette: dark forest panels, bronze trim, cream lettering (and the relic cards' gold frame)
        static readonly Color Bronze = new Color(0.886f, 0.761f, 0.494f);     // RuinTheme.Bronze
        static readonly Color StoneSlab = new Color(0.118f, 0.141f, 0.094f);  // RuinTheme.Panel
        static readonly Color StoneDark = new Color(0.165f, 0.196f, 0.133f);  // RuinTheme.PanelRaised
        static readonly Color CardGold = new Color(0.788f, 0.659f, 0.361f);   // the relic cards' frame line

        public TableZones3D(Transform parent, Func<Color, float, Material> mat, float k)
        {
            _parent = parent; _mat = mat; _k = k;
            _font = Resources.Load<Font>("Fonts/LibreBaskerville-Bold");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _inscription = Resources.Load<Font>("Fonts/Cinzel-Bold");
            if (_inscription == null) _inscription = _font;
        }

        // Card size on the table (world units, lying flat)
        float CardW => 1.4f * _k;
        float CardL => 1.95f * _k;
        float RowZ => 15.65f * _k;   // far enough out that the cards and their slab clear the sandstone border (it ends at 14.29)

        public void Rebuild(CrittersGameEngine e)
        {
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
            if (e == null || e.Players.Count == 0 || e.IsPreGame) return;
            _root = new GameObject("TableZones").transform;
            _root.SetParent(_parent, false);

            // EXCAVATION AREA: a weathered stone slab set into the table, with a carved plaque along its far (top) edge,
            // broken pillar stubs at its ends, and 5 card places
            float gap = 0.18f * _k;
            int slots = 5;
            float matW = slots * CardW + (slots + 1) * gap;
            float x0 = -matW / 2f + 0.9f * _k;
            float cx = x0 + matW / 2f;
            float cardZ = RowZ - 0.3f * _k;
            // the slab starts just outside the border's bronze lip, so no part of it sinks under the sandstone ring,
            // and stops short of the table's edge at its far corners
            float slabIn = 14.36f * _k, slabOut = 17.25f * _k;
            // (All At Once has no Excavation Area: only the decks are on the ledge)
            if (!e.AllAtOnce) Frame(new Vector3(cx, 0f, (slabIn + slabOut) / 2f), matW, slabOut - slabIn);
            if (!e.AllAtOnce) Plaque(new Vector3(cx, 0.06f, cardZ + CardL / 2f + 0.50f * _k), matW * 0.6f, 0.60f * _k, "Excavation Area", new Color(0.953f, 0.902f, 0.769f));
            for (int i = 0; i < (e.AllAtOnce ? 0 : slots); i++)
            {
                var pos = new Vector3(x0 + gap + CardW / 2f + i * (CardW + gap), 0.06f, cardZ);
                if (i < e.ExcavationArea.Count) Card(pos, e.ExcavationArea[i], TableZoneKind.ExcavationCard, i);
                else Slot(pos);   // empty place
                if (i < e.ExcavationArea.Count) Outline(pos + new Vector3(0f, -0.03f, 0f), CardW + 0.08f * _k, CardL + 0.08f * _k, 0.035f * _k, CardGold);
            }

            // RELIC DECK: a stack of facedown cards, taller the more cards are left
            float deckX = x0 - CardW / 2f - 0.8f * _k;
            int layers = Mathf.Clamp(Mathf.CeilToInt(e.RelicDeck.Count / 3f), 1, 14);
            var deck = new GameObject("RelicDeck").transform;
            deck.SetParent(_root, false);
            for (int l = 0; l < layers; l++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(deck, false);
                c.transform.localPosition = new Vector3(deckX + (l % 2) * 0.01f, 0.02f + l * 0.025f, cardZ);
                c.transform.localScale = new Vector3(CardW, 0.022f, CardL);
                c.GetComponent<Renderer>().sharedMaterial = _mat(l == layers - 1 ? new Color(0.36f, 0.24f, 0.13f) : new Color(0.25f, 0.17f, 0.10f), 0.3f);
            }
            float top = 0.03f + layers * 0.025f;
            CardBack(deck, new Vector3(deckX, top, cardZ), $"Relic\nDeck\n<size=40>{e.RelicDeck.Count} cards</size>");
            Collide(deck.gameObject, new Vector3(deckX, top / 2f, cardZ), new Vector3(CardW, top, CardL), TableZoneKind.RelicDeck, -1);

            // DISCARDED RELICS: faceup, the last one discarded on top; click it for the full list (to count cards)
            float discX = x0 + matW + CardW / 2f + 0.8f * _k;
            var disc = new GameObject("DiscardPile").transform;
            disc.SetParent(_root, false);
            int dLayers = Mathf.Clamp(Mathf.CeilToInt(e.RelicDiscardPile.Count / 2f), 1, 14);
            for (int l = 0; l < dLayers; l++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(disc, false);
                c.transform.localPosition = new Vector3(discX + ((l * 37) % 5 - 2) * 0.01f, 0.02f + l * 0.025f, cardZ);
                c.transform.localRotation = Quaternion.Euler(0f, (l * 53) % 7 - 3, 0f);
                c.transform.localScale = new Vector3(CardW, 0.022f, CardL);
                c.GetComponent<Renderer>().sharedMaterial = _mat(e.RelicDiscardPile.Count == 0 ? StoneDark : new Color(0.80f, 0.72f, 0.56f), 0.25f);
            }
            float dTop = 0.03f + dLayers * 0.025f;
            if (e.RelicDiscardPile.Count > 0)
            {
                var last = e.RelicDiscardPile[e.RelicDiscardPile.Count - 1];
                var art = RelicArt.TableMaterial(last.Id, _mat(Color.white, 0.1f));
                if (art != null) ArtQuad(disc, new Vector3(discX, dTop, cardZ), art);
                else Face(disc, new Vector3(discX, dTop, cardZ), last.Name, 44, CardW, CardL, new Color(0.2f, 0.12f, 0.06f));
            }
            else CardBack(disc, new Vector3(discX, dTop, cardZ), "<size=40>No discarded\nrelics yet</size>");
            Plaque(new Vector3(discX, 0.06f, cardZ + CardL / 2f + 0.45f * _k), CardW * 1.5f, 0.55f * _k, $"Discarded ({e.RelicDiscardPile.Count})", Bronze);
            Collide(disc.gameObject, new Vector3(discX, dTop / 2f, cardZ), new Vector3(CardW, Mathf.Max(0.2f, dTop), CardL), TableZoneKind.DiscardPile, -1);

            // BURNED AREA (only with the Firestarting Squirrels): piles of burned resource and relic cards on scorched stone
            if (e.Players.Any(p => p.Faction != null && p.Faction.Id == FactionId.FirestartingSquirrels))
            {
                float bx = deckX - CardW - 1.25f * _k;
                float bRow = 15.4f * _k, bCard = bRow - 0.3f * _k;   // the Burned Area keeps its old place
                var area = new GameObject("BurnedArea").transform;
                area.SetParent(_root, false);
                Slab(new Vector3(bx, 0f, bRow + 0.2f * _k), new Vector3(2f * CardW + 0.6f * _k, 0.05f, CardL + 1.5f * _k), new Color(0.36f, 0.20f, 0.14f), area);
                Outline(new Vector3(bx, 0.03f, bRow + 0.2f * _k), 2f * CardW + 0.66f * _k, CardL + 1.56f * _k, 0.08f * _k, Bronze, area, 0.03f);
                Plaque(new Vector3(bx, 0.06f, bCard + CardL / 2f + 0.62f * _k), 2f * CardW + 0.4f * _k, 0.62f * _k, "Burned Area", new Color(1f, 0.6f, 0.35f), area);
                Pile(area, new Vector3(bx - CardW / 2f - 0.1f * _k, 0.04f, bCard), e.BurnedResources.Count, new Color(0.45f, 0.30f, 0.18f),
                     $"Burned\nresources\n<size=48>{e.BurnedResources.Count}</size>");
                Pile(area, new Vector3(bx + CardW / 2f + 0.1f * _k, 0.04f, bCard), e.BurnedRelics.Count, new Color(0.30f, 0.12f, 0.10f),
                     $"Burned\nrelics\n<size=48>{e.BurnedRelics.Count}</size>");
                Collide(area.gameObject, new Vector3(bx, 0.2f, bRow), new Vector3(2f * CardW + 0.6f * _k, 0.4f, CardL + 0.9f * _k), TableZoneKind.BurnedArea, -1);
            }

            // THE LEDGE: every pile sits set back on one stone ledge across the far side of the terrace, with a low kerb
            // and broken pillar stubs behind it, so nothing looks perched on the edge
            bool burned = e.Players.Any(p => p.Faction != null && p.Faction.Id == FactionId.FirestartingSquirrels);
            float left = burned ? deckX - CardW - 1.25f * _k - (CardW + 0.5f * _k) : deckX - CardW / 2f - 0.55f * _k;
            float right = discX + CardW / 2f + 0.55f * _k;
            float zIn = slabIn - 0.25f * _k, zOut = slabOut + 0.75f * _k;
            var ledge = new GameObject("Ledge").transform;
            ledge.SetParent(_root, false);
            var stone = new Color(0.47f, 0.44f, 0.37f);
            Slab(new Vector3((left + right) / 2f, 0.0f, (zIn + zOut) / 2f), new Vector3(right - left, 0.03f, zOut - zIn), stone, ledge);
            Slab(new Vector3((left + right) / 2f, 0.02f, zIn + 0.06f * _k), new Vector3(right - left, 0.02f, 0.12f * _k), new Color(0.60f, 0.56f, 0.46f), ledge);   // the step's worn nosing
            Slab(new Vector3((left + right) / 2f, 0.14f, zOut - 0.18f * _k), new Vector3(right - left + 0.2f * _k, 0.34f, 0.36f * _k), new Color(0.40f, 0.38f, 0.32f), ledge);   // the kerb
            Slab(new Vector3((left + right) / 2f, 0.315f, zOut - 0.18f * _k), new Vector3(right - left + 0.3f * _k, 0.04f, 0.44f * _k), new Color(0.33f, 0.45f, 0.24f), ledge);   // moss along its top
            for (int i = 0; i <= 4; i++)
            {
                float x = Mathf.Lerp(left, right, i / 4f);
                var stub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                UnityEngine.Object.Destroy(stub.GetComponent<Collider>());
                stub.transform.SetParent(ledge, false);
                float h = 0.35f + ((i * 37) % 5) * 0.09f;
                stub.transform.localPosition = new Vector3(x, h, zOut - 0.18f * _k);
                stub.transform.localScale = new Vector3(0.42f * _k, h, 0.42f * _k);
                stub.GetComponent<Renderer>().sharedMaterial = _mat(new Color(0.55f, 0.52f, 0.44f), 0.2f);
                var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.Destroy(cap.GetComponent<Collider>());
                cap.transform.SetParent(ledge, false);
                cap.transform.localPosition = new Vector3(x, 2f * h, zOut - 0.18f * _k);
                cap.transform.localScale = new Vector3(0.48f * _k, 0.12f, 0.48f * _k);
                cap.GetComponent<Renderer>().sharedMaterial = _mat(new Color(0.33f, 0.47f, 0.24f), 0.15f);
            }
        }

        /// <summary>The Excavation Area's panel: a dark HUD-style slab with a bronze frame and an inner gold line.</summary>
        void Frame(Vector3 c, float w, float l, Transform parent = null)
        {
            Slab(c, new Vector3(w, 0.05f, l), StoneSlab, parent);
            Outline(c + new Vector3(0f, 0.03f, 0f), w + 0.06f * _k, l + 0.06f * _k, 0.10f * _k, Bronze, parent, 0.04f);
            Outline(c + new Vector3(0f, 0.03f, 0f), w - 0.30f * _k, l - 0.30f * _k, 0.03f * _k, CardGold, parent, 0.008f);
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                {
                    var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    UnityEngine.Object.Destroy(d.GetComponent<Collider>());
                    d.transform.SetParent(parent ?? _root, false);
                    d.transform.localPosition = c + new Vector3(sx * w / 2f, 0.06f, sz * l / 2f);
                    d.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                    d.transform.localScale = new Vector3(0.26f * _k, 0.03f, 0.26f * _k);
                    d.GetComponent<Renderer>().sharedMaterial = _mat(Bronze, 0.75f);
                }
        }

        /// <summary>A thin rectangular frame (4 bars) of the given color lying on the table.</summary>
        void Outline(Vector3 c, float w, float l, float bar, Color col, Transform parent = null, float h = 0.012f)
        {
            var m = _mat(col, 0.7f);
            for (int i = 0; i < 4; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(parent ?? _root, false);
                bool side = i >= 2; float sg = i % 2 == 0 ? -1f : 1f;
                b.transform.localPosition = c + (side ? new Vector3(sg * (w - bar) / 2f, h / 2f, 0f) : new Vector3(0f, h / 2f, sg * (l - bar) / 2f));
                b.transform.localScale = side ? new Vector3(bar, h, l) : new Vector3(w, h, bar);
                b.GetComponent<Renderer>().sharedMaterial = m;
            }
        }

        /// <summary>An empty card place: a recessed darker slot with a faint gold line.</summary>
        void Slot(Vector3 pos)
        {
            Slab(pos + new Vector3(0f, -0.02f, 0f), new Vector3(CardW, 0.01f, CardL), StoneDark);
            Outline(pos + new Vector3(0f, -0.015f, 0f), CardW, CardL, 0.025f * _k, new Color(CardGold.r, CardGold.g, CardGold.b) * 0.7f);
        }

        /// <summary>The top of a pile: the relic cards' dark frame with a gold line and a darker plate behind cream
        /// lettering, so the label stays readable against the table and the cards beside it.</summary>
        void CardBack(Transform parent, Vector3 pos, string text, float k = 1f)
        {
            float w = CardW * k, l = CardL * k;
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false);
            b.transform.localPosition = pos;
            b.transform.localScale = new Vector3(w, 0.004f, l);
            b.GetComponent<Renderer>().sharedMaterial = _mat(new Color(0.231f, 0.165f, 0.102f), 0.3f);   // #3B2A1A
            Outline(pos + new Vector3(0f, 0.002f, 0f), w * 0.92f, l * 0.94f, 0.03f * _k, CardGold, parent, 0.004f);
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(parent, false);
            plate.transform.localPosition = pos + new Vector3(0f, 0.003f, 0f);
            plate.transform.localScale = new Vector3(w * 0.78f, 0.004f, l * 0.56f);
            plate.GetComponent<Renderer>().sharedMaterial = _mat(new Color(0.118f, 0.141f, 0.094f), 0.3f);    // HUD panel
            Face(parent, pos + new Vector3(0f, 0.008f, 0f), text, 56, w * 0.78f, l * 0.56f, new Color(0.953f, 0.902f, 0.769f), TextAnchor.MiddleCenter, _inscription);
        }

        /// <summary>A stone slab with the ruin texture, tinted.</summary>
        void Slab(Vector3 pos, Vector3 scale, Color tint, Transform parent = null)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(m.GetComponent<Collider>());
            m.transform.SetParent(parent ?? _root, false);
            m.transform.localPosition = pos;
            m.transform.localScale = scale;
            m.GetComponent<Renderer>().sharedMaterial = StoneMaterial(tint);
        }

        readonly System.Collections.Generic.Dictionary<Color, Material> _stoneMats = new System.Collections.Generic.Dictionary<Color, Material>();
        Material StoneMaterial(Color tint)
        {
            if (_stoneMats.TryGetValue(tint, out var m) && m != null) return m;
            var tex = Resources.Load<Texture2D>("UI/ui_stone");
            m = new Material(_mat(tint, 0.12f));
            if (tex != null)
            {
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                m.mainTextureScale = new Vector2(2f, 1f);
            }
            _stoneMats[tint] = m;
            return m;
        }

        /// <summary>A carved plaque: a dark stone strip with inscription lettering, readable from the overview camera.</summary>
        void Plaque(Vector3 pos, float w, float l, string text, Color color, Transform parent = null)
        {
            Slab(pos, new Vector3(w, 0.04f, l), new Color(0.29f, 0.196f, 0.125f), parent);   // the relic cards' banner brown
            Outline(pos + new Vector3(0f, 0.02f, 0f), w, l, 0.035f * _k, CardGold, parent, 0.01f);
            Face(parent ?? _root, pos + new Vector3(0f, 0.025f, 0f), text, 120, w, l, color, TextAnchor.MiddleCenter, _inscription);
        }

        /// <summary>A broken column stub at the end of the Excavation Area.</summary>
        void Pillar(Vector3 pos, float height)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(_root, false);
            c.transform.localPosition = pos + new Vector3(0f, height / 2f, 0f);
            c.transform.localScale = new Vector3(0.42f * _k, height / 2f, 0.42f * _k);
            c.GetComponent<Renderer>().sharedMaterial = StoneMaterial(new Color(0.69f, 0.54f, 0.32f));
            var moss = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.Destroy(moss.GetComponent<Collider>());
            moss.transform.SetParent(_root, false);
            moss.transform.localPosition = pos + new Vector3(0f, height + 0.01f, 0f);
            moss.transform.localScale = new Vector3(0.44f * _k, 0.015f, 0.44f * _k);
            moss.GetComponent<Renderer>().sharedMaterial = _mat(new Color(0.40f, 0.56f, 0.24f), 0.05f);
        }

        void ArtQuad(Transform parent, Vector3 pos, Material art)
        {
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.Destroy(face.GetComponent<Collider>());
            face.transform.SetParent(parent, false);
            face.transform.localPosition = pos;
            face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            face.transform.localScale = new Vector3(CardW, CardL, 1f);
            face.GetComponent<Renderer>().sharedMaterial = art;
        }

        void Pile(Transform parent, Vector3 at, int count, Color c, string text)
        {
            int layers = Mathf.Clamp(Mathf.CeilToInt(count / 2f), 1, 12);
            for (int l = 0; l < layers; l++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(parent, false);
                g.transform.localPosition = at + new Vector3(((l * 37) % 5 - 2) * 0.012f, 0.02f + l * 0.025f, 0f);
                g.transform.localRotation = Quaternion.Euler(0f, (l * 53) % 9 - 4, 0f);
                g.transform.localScale = new Vector3(CardW * 0.9f, 0.022f, CardL * 0.9f);
                g.GetComponent<Renderer>().sharedMaterial = _mat(count == 0 ? new Color(0.15f, 0.12f, 0.1f) : c, 0.2f);
            }
            CardBack(parent, at + new Vector3(0f, 0.03f + layers * 0.025f, 0f), text, 0.9f);
        }

        void Card(Vector3 pos, RelicCardDef card, TableZoneKind kind, int index)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.name = $"Card_{card.Id}";
            go.transform.SetParent(_root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(CardW, 0.03f, CardL);
            go.GetComponent<Renderer>().sharedMaterial = _mat(new Color(0.93f, 0.86f, 0.70f), 0.25f);
            var artMat = RelicArt.TableMaterial(card.Id, _mat(Color.white, 0.1f));
            if (artMat != null)
            {
                // the illustrated card face lying on top of the card
                var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.Destroy(face.GetComponent<Collider>());
                face.name = "Art";
                face.transform.SetParent(_root, false);
                face.transform.localPosition = pos + new Vector3(0f, 0.017f, 0f);
                face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // face up, top of the card toward the far side
                face.transform.localScale = new Vector3(CardW, CardL, 1f);
                face.GetComponent<Renderer>().sharedMaterial = artMat;
                Collide(go, pos, Vector3.one, kind, index, local: true);
                return;
            }
            // no art for this card: a drawn card with a colored header band
            var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(band.GetComponent<Collider>());
            band.transform.SetParent(_root, false);
            band.transform.localPosition = pos + new Vector3(0f, 0.017f, CardL * 0.36f);
            band.transform.localScale = new Vector3(CardW * 0.96f, 0.005f, CardL * 0.22f);
            band.GetComponent<Renderer>().sharedMaterial = _mat(new Color(0.42f, 0.22f, 0.12f), 0.3f);
            string effect = card.EffectText.Length > 110 ? card.EffectText.Substring(0, 107) + "..." : card.EffectText;
            Face(_root, pos + new Vector3(0f, 0.022f, 0f),
                 $"<b><color=#FFF2D0>{card.Name}</color></b>\n\n<color=#7A3B12><b>Cost: {card.Cost}</b></color>\n\n<size=24><color=#2B1D12>{effect}</color></size>",
                 34, CardW, CardL, Color.white, TextAnchor.UpperCenter);
            Collide(go, pos, Vector3.one, kind, index, local: true);
        }

        /// <summary>A world-space text face lying flat on a card, readable from the overview camera (top toward the far side).</summary>
        void Face(Transform parent, Vector3 pos, string text, int size, float w, float l, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, Font font = null)
        {
            var cgo = new GameObject("Face", typeof(RectTransform), typeof(Canvas));
            cgo.transform.SetParent(parent, false);
            var rt = cgo.GetComponent<RectTransform>();
            float ppu = 300f / CardW;   // the same pixel density for every face, so text sizes compare across cards and plaques
            rt.sizeDelta = new Vector2(w * ppu, l * ppu);
            rt.localPosition = pos;
            rt.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rt.localScale = Vector3.one / ppu;
            cgo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var tgo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            tgo.transform.SetParent(cgo.transform, false);
            var trt = tgo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(16f, 8f); trt.offsetMax = new Vector2(-16f, -8f);
            var t = tgo.GetComponent<Text>();
            t.font = font ?? _font; t.text = text; t.fontSize = size; t.color = color; t.alignment = anchor;
            t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = 10;
            t.raycastTarget = false;
        }

        void Label(Vector3 pos, string text, int size, float width, Color color, Transform parent = null)
        {
            Face(parent ?? _root, pos, text, size, width, 0.45f * _k, color);
        }

        void Mat(Vector3 pos, Vector3 scale, Color c, Transform parent = null)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(m.GetComponent<Collider>());
            m.transform.SetParent(parent ?? _root, false);
            m.transform.localPosition = pos;
            m.transform.localScale = scale;
            m.GetComponent<Renderer>().sharedMaterial = _mat(c, 0.15f);
        }

        void Collide(GameObject go, Vector3 center, Vector3 size, TableZoneKind kind, int index, bool local = false)
        {
            var box = go.AddComponent<BoxCollider>();
            if (local) { box.center = Vector3.zero; box.size = new Vector3(1f, 8f, 1f); }   // the cube's own unit box, a little taller for easy clicks
            else
            {
                box.center = go.transform.InverseTransformPoint(_parent.TransformPoint(center));
                box.size = size;
            }
            var r = go.AddComponent<TableObjectRef>();
            r.Kind = kind; r.Index = index;
        }
    }
}
