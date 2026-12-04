# Overgrown relic UI prompt

Replaces the look in RUINS_STYLE_PROMPT.md. The goal: a crisp, readable "jungle temple inventory bar" style, like a polished pixel-adventure game. No grain, no noise, no busy stone photo textures behind text.

There are two parts. Part 1 is the style guide: paste it into any chat or task that changes the UI. Part 2 is a set of image-generator prompts for the actual frame, button and slot art.

---

## Part 1: Style guide

You are designing the user interface for **Critters of Calamity**, a digital tabletop strategy game where woodland factions fight over the overgrown ruins of a lost civilization. The UI should look like it was carved from the same temple as the ruins on the board: sandstone and bronze frames, dark inset panels, and moss creeping over the edges. It must stay easy to read at a glance.

### The look in one sentence

Chunky carved sandstone-and-bronze frames with a dark outline, around flat, almost-black olive panels, with light text on top and a little moss on the corners.

### Rules

1. **Flat fills, no texture behind text.** Panel interiors are a single flat color (or a very soft two-stop vertical gradient). No grain, noise, stone photos, paper fibre or speckle anywhere text sits. Texture lives only in the frame border.
2. **Frames do the decorating.** Every panel, button and slot gets a carved frame: a 1 px dark outline, then a sandstone/bronze band 6 to 10 px wide with hand-shaded bevels (a light highlight on the top-left inner edge, a shadow on the bottom-right), then a 1 px dark inner line. Corners get a small carved stud or square knot. Shading is done in 2 or 3 flat tones, not soft airbrush.
3. **Dark slots, light text.** Content sits in dark inset wells (like the item slots in the reference): near-black olive with a 2 px inner shadow at the top. Text on them is warm cream. Contrast between text and its background must be at least 7:1 for body text.
4. **Moss is decoration and "go".** Small moss and vine clumps hang over the top corners of the large windows only (Turn Guide, Objective, Activity, popups). Moss green as a fill marks what you can do right now (primary button, current phase, legal choices).
5. **Ember red is for endings and warnings only.** End Turn, Leave Game, illegal-move messages.
6. **Crisp edges.** Sprites are drawn at 2x and filtered so edges stay sharp. No blur, no glow halos, no drop shadows larger than 3 px.
7. **Hierarchy through frames, not color.** Big windows get the thick carved frame with moss; buttons get a thinner frame; small chips and tags get only an outline.

### Palette

| Name | Hex | Use |
|---|---|---|
| Outline | #1A140C | the dark line around every frame |
| Sandstone shadow | #7A5A32 | frame bevel, dark side |
| Sandstone | #B08A52 | frame band, main tone |
| Bronze highlight | #E2C27E | frame bevel, light side; headings |
| Panel | #1E2418 | window and slot interiors (flat) |
| Panel raised | #2A3222 | list rows, hovered slots |
| Cream text | #F2E8CF | body text on panels |
| Muted text | #B9AE92 | secondary text, disabled |
| Moss | #6FA33A | primary buttons, "you can do this now" |
| Leaf | #3E6B2A | current phase, selected tab |
| Sky teal | #6FA9A0 | links, info highlights (rare) |
| Ember | #B4432A | End Turn, Leave Game, warnings |

Faction colors appear only as a small crest, a strip or a name color, never as a panel fill.

### Type

- **Headings:** Cinzel Bold, only at 18 px and up, for window titles, phase names and the Excavation Area plaque. Never for sentences. Color Bronze highlight on Panel.
- **Body:** a clean, open serif or humanist sans that stays readable small, such as Alegreya Sans (Medium for body, Bold for names) or Source Serif 4 Semibold. Replace Libre Baskerville for body text: its thin strokes are what disappear on textured backgrounds.
- **Sizes at 1080p:** body 16 px, minimum 14 px; buttons 16 px bold; window titles 20 to 24 px; big numbers (Authority) 28 px.
- Line height 1.35 for body text. No text over images or textures without a dark plate behind it.
- Sentence case for everything except Cinzel headings.

### Components

- **Window:** thick carved frame (10 px band), moss clumps on the top two corners, flat Panel interior, a title plate centred on the top edge (a small carved stone tab with Cinzel text).
- **Button:** thinner frame (6 px band), interior Panel raised. Primary buttons have a Moss interior with dark text; danger buttons Ember with cream text. Hover: interior lightens one step. Pressed: bevel flips (dark top-left, light bottom-right). Disabled: interior Panel, text Muted, frame desaturated.
- **Slot:** square, Panel interior with a top inner shadow, thin frame, used for cards in hand, resources and table zones. Selected slot: the frame turns Bronze highlight and gets a 2 px Moss inner line.
- **Bottom bar:** one long carved band across the bottom, like the inventory bar in the reference, holding the hand of relic cards as slots and the resources as small icon slots with counts.
- **Tooltip:** small Panel box, 1 px Outline, 3 px Sandstone border, no moss.
- **Toast (illegal move):** Panel box with a 2 px Ember left edge and cream text.

### Do not

- Put grain, noise, fibre, parchment or stone photo textures behind any text.
- Use more than one frame thickness inside the same component.
- Add vines or moss anywhere except the top corners of large windows.
- Use thin or light-weight fonts, or Cinzel for anything longer than four words.
- Use glossy gradients, glass effects, neon glows or soft drop shadows.

---

## Part 2: Image-generator prompts for the UI art

Generate each on a transparent background, front-on, no perspective, no text, no characters. Each one becomes a 9-slice sprite, so the edges must be even and the corners self-contained.

**Window frame (512 x 512)**
> Game UI window frame, front view, carved ancient temple sandstone and aged bronze border about 40 px thick, crisp hand-shaded pixel-art style with 3 tones per material and a 4 px near-black outline, small square carved studs in each corner, a few clumps of bright green moss and short hanging vines draped over the top-left and top-right corners only, completely flat dark olive-black interior (#1E2418) with no texture, transparent outside, symmetric, sharp edges, no text, no glow, no noise.

**Button (256 x 96)**
> Game UI button, front view, rectangular carved sandstone and bronze frame about 16 px thick, light bevel on the top-left inner edge and dark bevel on the bottom-right, 3 px near-black outline, small carved knot at each corner, flat dark olive interior (#2A3222) with no texture, crisp pixel-art shading, transparent outside, no text, no moss, no glow.

**Card or item slot (128 x 128)**
> Game UI inventory slot, square, front view, thin carved sandstone and bronze frame about 10 px thick with a 2 px near-black outline, flat near-black olive interior with a soft inner shadow along the top edge, crisp pixel-art shading, transparent outside, no text, no icon.

**Title plate (384 x 72)**
> Small carved stone name plate for the top of a game window, front view, sandstone with bronze trim, notched ends, flat dark center area for text, crisp pixel-art shading, 3 px near-black outline, transparent background, no text.

**Moss corner (128 x 128)**
> A clump of bright jungle moss with two short hanging vines and a few small leaves, drawn to sit over the top-left corner of a stone frame, crisp pixel-art style, transparent background, no frame, no stone.

**Bottom bar (1920 x 140)**
> Long horizontal game HUD bar, front view, carved sandstone and bronze band like a jungle temple inventory bar, evenly repeating carved pattern, small studs every 120 px, flat dark olive inset strip along the middle for item slots, crisp pixel-art shading, 4 px near-black outline, transparent background, no text, no icons.

After generating: trim to the exact sizes, check the interior is one flat color (fill it flat if the generator added texture), and save into Assets/Resources/UI with the same names as the current sprites (ui_frame, ui_button, ui_slot, ui_plate, ui_moss, ui_bar).
