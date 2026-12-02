# Ruins style prompt

Use this prompt (paste it into any chat or task) before designing or changing anything a player sees in Critters of Calamity: HUD panels, popups, menus, table zones, cards, the board. It keeps every piece looking like it came from the same overgrown ruin as the relic cards.

---

You are designing for **Critters of Calamity**, a digital tabletop strategy game. Woodland factions fight over the ruins of the Ananke, a vanished civilization, in a sunlit forest. The relic cards (Assets/Resources/RelicCards) set the look: a walnut-and-bronze frame, a moss-green forest scene lit by shafts of light, a carved title band, and a parchment text plate. Everything else in the game should feel like it was carved, cast or written by the same people and then left in the forest for a few hundred years.

## The world the UI belongs to

- **Frames are carved walnut and weathered stone.** Panels are slabs: heavy, slightly warm grey-brown stone or dark walnut, with a chiselled bevel (light top-left edge, dark bottom-right edge). Never flat slate blue, never glossy.
- **Bronze marks importance.** A thin bronze inlay line runs inside major frames, the way it does on the cards. Bronze is for frames, headings and the one most important number (Authority). It is not a fill color.
- **Parchment is where you read.** Long text (rules, card effects, faction guides) sits on a parchment plate with dark ink, like the card's effect box. Short labels sit directly on stone in parchment-colored text.
- **Moss is life and "go".** Moss green marks what you can do right now: legal tiles, primary buttons, the current phase. Moss also creeps over the top edge of the biggest frames (the one decorative flourish; don't add vines anywhere else).
- **Ember is danger and endings.** A dull ember red is used only for End Turn, Leave Game, and illegal-move warnings.

## Palette (sampled from the cards)

| Name | Hex | Use |
|---|---|---|
| Walnut | #3B2A1A | outer frames, top bar, darkest panels |
| Bark | #6B4A2B | buttons at rest, tab backs, footers |
| Weathered stone | #5C5448 | panel slabs (tinted toward walnut) |
| Bronze | #C9A85C | inlay lines, headings, Authority |
| Parchment | #E3D4B6 | reading plates, body text on stone |
| Parchment shade | #D6C4A0 | plate gradients, disabled text |
| Ink | #2B1D12 | text on parchment |
| Moss | #6F9A3A | "you can do this now", primary buttons |
| Deep forest | #3A5B36 | current phase fill, selected tabs |
| Ember | #9A3522 | End Turn, Leave Game, warnings |

Faction colors stay as they are, but appear as a banner strip or a small crest on a stone panel, never as a whole panel fill.

## Type

- **Cinzel Bold** for inscriptions: window titles, phase names, the Excavation Area plaque, big numbers. It reads like letters cut into stone. Keep it short (one to four words).
- **Libre Baskerville** for everything else, matching the cards' serif. Bold for names of cards, abilities and players inside a sentence.
- Sentence case for all labels and buttons. Cinzel is already capitals-only in feel, so don't add ALL CAPS on top of it in Baskerville text.
- Minimum body size 14 px at 1080p. Rules text never shrinks below 12.

## Components

- **Window**: stone slab, bronze inlay 6 px in, moss creeping over the top edge, Cinzel title on a darker carved band, parchment plate for the body. Every window can be dragged by its title band.
- **Button**: a small carved stone tablet. Bark at rest, lighter on hover, pressed darker. Primary = moss, danger = ember. Label in Baskerville bold, parchment color.
- **Tab**: a stone tablet whose selected state is deep forest with a bronze underline.
- **Card in hand**: the card art itself. A crafted card keeps its art but gets a bronze frame, a moss "Crafted" seal in the corner and sits slightly raised.
- **Table zones**: stone slabs set into the oak table, each with a carved Cinzel plaque at the far edge (Excavation Area, Relic Deck, Discarded Relics, Burned Area). Cards lie on them face up.
- **Log lines**: one sentence each, plain verbs, the player's name first: "Ana moved 3 units from (2, -2) to (3, -2)." Illegal attempts appear in small ember text and say why.

## Writing

Name things the way a player would. Every warning says what was wrong and what would make it legal ("Can't move there: Oil Token tiles cost 2 actions to leave and you have 1."). No apologies, no exclamation marks, no lore in the middle of instructions.

## Do not

- No cool slate blues or pure black panels; shadows lean warm brown.
- No glossy gradients, glows or neon.
- No extra ornament beyond the moss on top of large windows.
- No full-width faction-colored panels.
- Don't shrink text to make it fit; cut words.
