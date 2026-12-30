#if UNITY_EDITOR || DEBUG
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Developer hotkeys (Editor and development builds only), for checking visuals quickly:
    ///   F9  start a local 4-player game and play through dice, faction picks and setup automatically
    ///   F10 play 40 random legal actions (moves, abilities, recruits, battles...) to fill the board
    ///   F11 point the camera at the busiest tile (press again for the next busiest)
    ///   F8  hide or show the whole HUD (for clean screenshots of the board)
    ///   Page Down  slow motion on/off
    ///   F12 board animation showcase: each press does the next of move, loot, recruit, battle (camera on the tile)
    /// Everything goes through the normal command path, exactly like button clicks.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private static readonly FactionId[] DebugFactionOrder =
            { FactionId.ShrewdNegotiators, FactionId.ToadstoolApothecaries, FactionId.Cockatrice, FactionId.Kaiser, FactionId.CapybaraCaravan, FactionId.TroubleMakingTanukis, FactionId.HordeOfTheMillions, FactionId.FirestartingSquirrels,
              FactionId.CurlyTail, FactionId.PlatypusPapacy, FactionId.Necromouser, FactionId.BriaredFlower, FactionId.GoatCabal,
              FactionId.CarnivorousQueen, FactionId.GlacierKingdom };
        private System.Random _debugRng = new System.Random(7);
        private int _debugFocusIndex;
        private int _debugSetups = (System.Environment.TickCount & 0x7fffffff) % 11;  // different factions each play session
        private bool _debugBusy;

        private void DebugHotkeys()
        {
            var kb = Keyboard.current;
            if (_mpManager == null || _debugBusy) return;
#if UNITY_EDITOR
            // Builds/debug-request.txt: "auto" = F9 (start a game), "actions N" = F10 (N random actions)
            if (Time.frameCount % 30 == 0 && System.IO.File.Exists("Builds/debug-request.txt"))
            {
                string req = "";
                try { req = System.IO.File.ReadAllText("Builds/debug-request.txt").Trim(); System.IO.File.Delete("Builds/debug-request.txt"); } catch { }
                var parts = req.Split(' ');
                if (parts[0] == "auto") { StartCoroutine(DebugAutoStart()); return; }
                // "aao": like auto, but an All At Once game
                // "rfbots [FactionId]": a Rapidfire game against 3 Medium bots (you play the faction given, if any)
                if (parts[0] == "rfbots")
                {
                    FactionId? f = null;
                    if (parts.Length > 1 && System.Enum.TryParse<FactionId>(parts[1], out var fid)) f = fid;
                    _mpManager.StartBotGame(f, new[] { BotLevel.Medium, BotLevel.Medium, BotLevel.Medium });
                    return;
                }
                if (parts[0] == "aao") { _mpManager.PendingAllAtOnce = true; StartCoroutine(DebugAutoStart()); return; }
                // "develop": All At Once, finish everyone's Develop step (keep the first relic, loot nothing, end each phase)
                if (parts[0] == "develop" && _engine != null && _engine.AllAtOnce)
                {
                    for (int g = 0; g < 200 && _engine.AaoStep == CrittersGameEngine.AllAtOnceStep.Develop && _engine.WinnerPlayerIndex < 0; g++)
                    {
                        var c = _engine.PendingChoice;
                        if (c != null)
                        {
                            int opt = c.Kind == "aao_relic_pick" ? 0 : c.CanSkip ? CrittersGameEngine.ChooseSkip : c.Options.Count > 0 ? 0 : CrittersGameEngine.ChooseTile;
                            _mpManager.Submit(GameCommand.Choice(opt, c.Tiles.Count > 0 ? c.Tiles[0] : default(HexCoord)));
                        }
                        else _mpManager.Submit(GameCommand.Make(GameCommandType.AdvancePhase));
                    }
                    return;
                }
                // "lanebattle": All At Once, Maneuver: 3 of the next player's basic units join the turn player's biggest group, which attacks them
                if (parts[0] == "lanebattle" && _engine != null && _engine.AllAtOnce && _engine.CurrentPhase == TurnPhase.MainPhase && _engine.PendingBattle == null && _engine.PendingChoice == null)
                {
                    var me = _engine.Players[_engine.CurrentTurnPlayerIndex];
                    var foe = _engine.Players[(me.PlayerIndex + 1) % _engine.Players.Count];
                    var t = _engine.Board.Values.Where(x => x.Units.Count(u => u.OwnerPlayerIndex == me.PlayerIndex) > 0 && !x.Units.Any(u => u.OwnerPlayerIndex != me.PlayerIndex))
                                                .OrderByDescending(x => x.Units.Count).FirstOrDefault();
                    var basic = foe.Faction.Units.FirstOrDefault(u => !u.IsSpecialUnit);
                    if (t != null && basic != null)
                    {
                        _engine.SpawnUnit(t.Coord, basic.Id, foe, 3, true);
                        while (t.Units.Count(u => u.OwnerPlayerIndex == me.PlayerIndex) < 3)
                        {
                            var mine = me.Faction.Units.FirstOrDefault(u => !u.IsSpecialUnit);
                            if (mine == null || _engine.SpawnUnit(t.Coord, mine.Id, me, 1, true).Count == 0) break;
                        }
                        _mpManager.Submit(GameCommand.Battle(t.Coord));
                    }
                    return;
                }
                // "book [tab]" opens the faction book (tabs: sheet, f:<id>, relics, rules), "bookclose" shuts it, "menu" toggles Activity
                if (parts[0] == "book" && ToolkitOn && _toolkit.Codex != null) { _toolkit.Codex.Open(parts.Length > 1 ? parts[1] : null); return; }
                if (parts[0] == "bookclose" && ToolkitOn && _toolkit.Codex != null) { _toolkit.Codex.Close(); return; }
                if (parts[0] == "menu") { ToolkitToggleActivity(); return; }
                // "autopilot": in a game against bots, a Medium bot plays the person's seat too (watch a whole game)
                if (parts[0] == "autopilot") { DebugAutopilotUntil = parts.Length > 2 && parts[1] == "until" ? parts[2].Split(',') : null; DebugAutopilot = DebugAutopilotUntil != null || !DebugAutopilot; Debug.Log($"[Bots] autopilot {DebugAutopilot}"); return; }
                if (parts[0] == "portrait")
                {
                    var sb = new System.Text.StringBuilder("[Portrait]");
                    foreach (var f in RulebookDatabase.GetAllFactions().Take(3))
                        sb.Append($"\n  {f.Name} / {f.Units[0].Name}: {CrittersOfCalamity.Visuals.UnitPortraits.Diagnose(f.Units[0], f)}");
                    try { System.IO.File.AppendAllText("Builds/undermouse.txt", sb + "\n"); } catch { }
                    return;
                }
                if (parts[0] == "pick" && ToolkitOn && Mouse.current != null)
                {
                    // logs the UI Toolkit element under the mouse and its parents, to find what eats a click
                    var panel = _toolkit.Root.panel;
                    var mp = Mouse.current.position.ReadValue();
                    var pp = UnityEngine.UIElements.RuntimePanelUtils.ScreenToPanel(panel, new Vector2(mp.x, Screen.height - mp.y));
                    var sb = new System.Text.StringBuilder($"[Pick] mouse {mp} panel {pp}:");
                    for (var x = panel.Pick(pp); x != null; x = x.parent) sb.Append($"\n  {x.GetType().Name} '{x.name}' [{string.Join(" ", x.GetClasses())}] {x.worldBound}");
                    try { System.IO.File.AppendAllText("Builds/undermouse.txt", sb + "\n"); } catch { }
                    return;
                }
                if (parts[0] == "hpfx" && _engine != null)
                {
                    // checks the battle damage numbers: a "-1 HP" over the first tile with units
                    var ht = _engine.Board.Values.FirstOrDefault(x => x.Units.Count > 0);
                    if (ht != null)
                    {
                        _boardRenderer.FocusCameraOnCoord(ht.Coord, 7f);
                        _boardRenderer.SpawnFloatingText(ht.Coord.ToWorldPosition(_boardRenderer.HexRadius) + Vector3.up * 1.4f, "-1 HP", new Color(1f, 0.22f, 0.18f));
                    }
                    return;
                }
                if (parts[0] == "ledger" && _engine != null && _engine.NegotiatorPlayer != null) { ShowShrewShop(); return; }
                // "stall": fills the Mole's stall with other factions' units (a special one too), then opens the Ledger
                if (parts[0] == "stall" && _engine != null && _engine.NegotiatorPlayer != null)
                {
                    _engine.Stall.Clear();
                    foreach (var pl in _engine.Players.Where(x => x != _engine.NegotiatorPlayer))
                    {
                        if (_engine.Stall.Count >= CrittersGameEngine.StallSize) break;
                        var d = _engine.Stall.Count == 0 ? pl.Faction.Units.FirstOrDefault(u => u.IsSpecialUnit) : pl.Faction.Units.FirstOrDefault(u => !u.IsSpecialUnit);
                        if (d != null) _engine.Stall.Add(new CrittersGameEngine.StolenUnit { Def = d, FromSeat = pl.PlayerIndex });
                    }
                    ShowShrewShop(); return;
                }
                if (parts[0] == "evolve") { var q = _engine?.Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.CarnivorousQueen); if (q != null) ShowMutationDraft(q); return; }
                if (parts[0] == "brewbench") { var t = _engine?.Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.ToadstoolApothecaries); if (t != null) ShowBrewWindow(t); return; }
                if (parts[0] == "tradervisit" && _engine != null && _engine.TradedGoodsStall.Count > 0)
                {
                    var fake = new PendingChoiceState { Kind = "trader_visit", PlayerIndex = _engine.CurrentTurnPlayerIndex, Title = "The Capybara Trader is here",
                        Prompt = "The Capybara Trader arrived on your tile. You may buy one Traded Good, or not.", CanSkip = true, SkipLabel = "Don't buy anything" };
                    foreach (var g in _engine.TradedGoodsStall) { fake.Options.Add(g.Title); fake.OptionEnabled.Add(true); }
                    RefreshTraderWindow(fake, true); return;
                }
                if (parts[0] == "gizzardsheet") { var ck = _engine?.Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.Cockatrice); if (ck != null) ShowGizzardCheatsheet(ck); return; }
                if (parts[0] == "queensheet") { var qn = _engine?.Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.CarnivorousQueen); ShowQueenEvolutionSheet(qn); return; }
                if (parts[0] == "mutations") { var qn = _engine?.Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.CarnivorousQueen); ShowQueenEvolutionSheet(qn, true); return; }
                if (parts[0] == "announce") { OnEngineAnnouncement("Rotten!", "Player 2 drew 1 Rotten card from the Toadstool Apothecaries: a random unit of theirs gains a poison counter for each, and the Apothecaries gain 1 Authority each. Rotten cards can't be crafted, disassembled or spent, and count toward the limits."); return; }
                // "piece unit_id": the full details of the first unit with that id (to check meters and the layout)
                if (parts[0] == "piece" && parts.Length > 1 && _engine != null)
                {
                    var u = _engine.AllUnits.FirstOrDefault(x => x.Definition.Id == parts[1]);
                    if (u == null) return;
                    var go = new GameObject("DebugPieceRef"); var pr = go.AddComponent<PieceRef>();
                    pr.Kind = PieceKind.Unit; pr.Unit = u; var tl = _engine.FindUnitTile(u); if (tl != null) pr.Coord = tl.Coord;
                    _clickUsedByAction = false; HandlePieceClicked(pr); Destroy(go, 1f); return;
                }
                if (parts[0] == "uishot") { ScreenCapture.CaptureScreenshot("Builds/UiShot.png"); return; }
                if (parts[0] == "fx" && parts.Length > 1 && _engine != null && _engine.Players.Count > 0 && !_engine.IsPreGame && _boardRenderer != null)
                {
                    // "fx <ability_id>": plays that ability's animation from a unit of the faction that has it, at a nearby tile
                    var who = _engine.Players.FirstOrDefault(pl => pl.Faction != null && _engine.GetFactionAbilities(pl).Any(x => x.Id == parts[1])) ?? _engine.Players[_engine.CurrentTurnPlayerIndex];
                    var home = _engine.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == who.PlayerIndex)).OrderByDescending(t => t.Units.Count).FirstOrDefault();
                    if (home != null)
                    {
                        var near = home.Coord.GetNeighbors().Where(n => _engine.Board.ContainsKey(n)).ToList();
                        HexCoord a = near.Count > 0 ? near[0] : home.Coord, b = near.Count > 2 ? near[2] : a;
                        _boardRenderer.FocusCameraOnCoord(home.Coord, 5.5f);
                        _boardRenderer.DebugAbilityFx(who.PlayerIndex, parts[1], a, b);
                    }
                    return;
                }
                if (parts[0] == "route" && _engine != null && _engine.Players.Count > 0 && !_engine.IsPreGame && _boardRenderer != null)
                {
                    // "route [walk|leap|burrow] [unit_id]": moves a unit along a bending route the way an ability would
                    var kind = parts.Length > 1 && parts[1] == "leap" ? TravelKind.Leap : parts.Length > 1 && parts[1] == "burrow" ? TravelKind.Burrow : TravelKind.Walk;
                    var u = parts.Length > 2 ? _engine.AllUnits.FirstOrDefault(x => x.Definition.Id == parts[2]) : null;
                    if (u == null) u = _engine.AllUnits.FirstOrDefault(x => x.OwnerPlayerIndex == _engine.CurrentTurnPlayerIndex && !x.Definition.IsSpecialUnit);
                    var path = u != null ? _engine.DebugRoute(u, 4, kind) : null;
                    if (path != null) { _boardRenderer.FocusCameraOnCoord(path[path.Count / 2], 7.5f); _boardRenderer.RebuildPieces(); }
                    return;
                }
                if (parts[0] == "select" && _boardRenderer != null && parts.Length > 2) { int q, r; if (int.TryParse(parts[1], out q) && int.TryParse(parts[2], out r)) _boardRenderer.SelectHex(new HexCoord(q, r)); return; }
                if (parts[0] == "actions") { int n = 40; if (parts.Length > 1) int.TryParse(parts[1], out n); StartCoroutine(DebugRandomActions(n)); return; }
            }
#endif
            if (kb == null) return;
            if (kb.f9Key.wasPressedThisFrame) StartCoroutine(DebugAutoStart());
            else if (kb.f10Key.wasPressedThisFrame) StartCoroutine(DebugRandomActions(40));
            else if (kb.f11Key.wasPressedThisFrame) DebugFocusBusiestTile();
            else if (kb.f8Key.wasPressedThisFrame && _canvas != null) _canvas.enabled = !_canvas.enabled;
            else if (kb.f7Key.wasPressedThisFrame) DebugCycleCurlyTailGear();
            else if (kb.f6Key.wasPressedThisFrame) DebugLogUnderMouse();
            else if (kb.f3Key.wasPressedThisFrame) OpenSettings();   // the gear sits where the editor's mouse can't reach
            else if (kb.f4Key.wasPressedThisFrame)
            {
                bool can = _mpManager.CanUndo(_mpManager.UndoSeat, out var why);
                int before = _engine.MainPhaseActionsRemaining;
                _mpManager.RequestUndo();
                string msg = $"[Undo] can={can} reason={why} actionsLeft {before} -> {_mpManager.Engine.MainPhaseActionsRemaining}";
                Debug.Log(msg);
#if UNITY_EDITOR
                try { System.IO.File.AppendAllText("Builds/undermouse.txt", msg + "\n"); } catch { }
#endif
            }
            else if (kb.f5Key.wasPressedThisFrame) { _objectiveDetails = !_objectiveDetails; ApplyRightColumnLayout(); RefreshRightColumn(); }
            else if (kb.f2Key.wasPressedThisFrame && _toolkit != null && _toolkit.HudView != null) _toolkit.HudView.DebugCycleOpponentCard();
            else if (kb.f1Key.wasPressedThisFrame) DebugPanelStates();
            else if (kb.f12Key.wasPressedThisFrame) StartCoroutine(DebugAnimShowcase());
            else if (kb.pageDownKey.wasPressedThisFrame) Time.timeScale = Time.timeScale < 0.5f ? 1f : 0.12f;   // slow motion for checking animations
        }

        /// <summary>F1: puts every panel that only shows up mid-game on screen (a Crusade, a Horned Beast restriction on everyone) to check the layout.</summary>
        private void DebugPanelStates()
        {
            if (_engine == null || _engine.Players.Count == 0) return;
            if (_crusadePanel != null && _crusadePanel.activeSelf) { _crusadeMinimized = !_crusadeMinimized; RefreshCrusadePanel(); return; }   // pressed again: flip the strip
            foreach (var p in _engine.Players)
            {
                if (p.Faction != null && p.Faction.Id == FactionId.PlatypusPapacy) { p.CrusadeActive = true; p.CrusadeTurnsRemaining = 2; }
                p.SubservienceRestriction = 1 + (p.PlayerIndex % 3); p.SubservienceTurnsLeft = 2;
            }
            if (!_engine.Players.Any(p => p.Faction != null && p.Faction.Id == FactionId.PlatypusPapacy))
            { var p0 = _engine.Players[0]; p0.CrusadeTurnsRemaining = 2; _debugCrusadeAny = true; }
            RefreshCrusadePanel(); RefreshTurnGuide(); RefreshRightColumn();
            _toolkit?.MarkDirty();
        }

        /// <summary>F6: logs every UI object under the mouse (uGUI and UI Toolkit), top first, to find what eats clicks.</summary>
        private void DebugLogUnderMouse()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            var mouse = Mouse.current;
            if (es == null || mouse == null) return;
            var data = new UnityEngine.EventSystems.PointerEventData(es) { position = mouse.position.ReadValue() };
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(data, hits);
            var sb = new System.Text.StringBuilder($"[UnderMouse] at {data.position}: ");
            foreach (var h in hits)
            {
                string path = h.gameObject.name; var t = h.gameObject.transform.parent;
                for (int i = 0; i < 3 && t != null; i++, t = t.parent) path = t.name + "/" + path;
                sb.Append($"\n  {path} (module {h.module?.GetType().Name}, order {h.sortingOrder}, depth {h.depth})");
            }
            Debug.Log(sb.ToString());
#if UNITY_EDITOR
            try { System.IO.File.AppendAllText("Builds/undermouse.txt", sb + "\n"); } catch { }
#endif
        }

        private IEnumerator DebugAutoStart()
        {
            _debugBusy = true;
            if (_engine == null || _engine.Players.Count == 0)
            {
                _mpManager.StartLocalLobby(4);
                yield return null;
                _mpManager.StartMatch();
                yield return null;
            }
            int offset = (_debugSetups++ & 0x7fffffff) % DebugFactionOrder.Length;  // each F9 game seats a different set of factions
#if UNITY_EDITOR
            // Builds/debug-offset.txt (a number) fixes the first faction of the next F9 game (0 = the newest factions)
            try { if (System.IO.File.Exists("Builds/debug-offset.txt")) { offset = int.Parse(System.IO.File.ReadAllText("Builds/debug-offset.txt").Trim()) % DebugFactionOrder.Length; System.IO.File.Delete("Builds/debug-offset.txt"); } } catch { }
#endif
            int guard = 0;
            while (_engine != null && _engine.IsPreGame && guard++ < 400)
            {
                if (_engine.IsBanVoting)
                {
                    int voter = _engine.SeatsToBanVote[0];
                    var c = _engine.BanCandidates;
                    _mpManager.Submit(GameCommand.BanVote(c[_debugRng.Next(c.Count)]), voter);
                }
                else if (_engine.CurrentPhase == TurnPhase.PreGame_FactionPick)
                {
                    int seat = _engine.CurrentFactionPicker;
                    var pick = Enumerable.Range(0, DebugFactionOrder.Length)
                        .Select(i => DebugFactionOrder[(i + offset) % DebugFactionOrder.Length])
                        .Concat(RulebookDatabase.GetAllFactions().Select(x => x.Id))
                        .First(f => _engine.CanPickFaction(seat, f));
                    _mpManager.Submit(GameCommand.PickFaction(pick), seat);
                }
                else if (_engine.CurrentPhase == TurnPhase.PreGame_ReverseFactionSetup)
                {
                    var legal = _engine.LegalSetupTiles();
                    if (legal.Count > 0)
                        _mpManager.Submit(GameCommand.SetupPlace(legal[_debugRng.Next(legal.Count)]), _engine.CurrentSetupPlayer);
                }
                else if (_engine.PreGameSeatsToRoll.Count > 0)
                    _mpManager.Submit(GameCommand.RollDice(), _engine.PreGameSeatsToRoll[0]);
                yield return new WaitForSeconds(0.05f);
            }
            _debugBusy = false;
        }

        /// <summary>F7 (local test only): put the next Golden Arms or Armor piece on Curly Tail to check the gear visuals; after all five, strip them.</summary>
        private void DebugCycleCurlyTailGear()
        {
            if (_engine == null) return;
            foreach (var tile in _engine.Board.Values)
                foreach (var u in tile.Units)
                {
                    if (u.Definition.Id != "curly_tail") continue;
                    var all = _engine.Players[u.OwnerPlayerIndex].Faction.Equipment.Where(e => e.TargetUnitId == "curly_tail").ToList();
                    var next = all.FirstOrDefault(e => !u.EquippedItems.Exists(x => x.Id == e.Id));
                    if (next != null) u.EquippedItems.Add(next); else u.EquippedItems.Clear();
                    _boardRenderer?.RebuildPieces();
                    _boardRenderer?.FocusCameraOnCoord(tile.Coord, 5f);
                    return;
                }
        }

        private IEnumerator DebugRandomActions(int count)
        {
            _debugBusy = true;
            for (int i = 0; i < count && _engine != null && !_engine.IsPreGame && _engine.CurrentPhase != TurnPhase.GameOver; i++)
            {
                var cmd = DebugPickCommand();
                _mpManager.Submit(cmd, GameCommandExecutor.RequiredSeat(_engine, cmd));
                yield return new WaitForSeconds(0.05f);
            }
            _debugBusy = false;
        }

        private GameCommand DebugPickCommand()
        {
            var r = _debugRng;
            if (_engine.IsBattlePending)
            {
                var bd = _engine.PendingBattle.CurrentDecision;
                if (bd != null && bd.Options.Count > 0) return GameCommand.BattleOption(r.Next(bd.Options.Count));
                return GameCommand.BattleDecision(r.Next(2) == 0);
            }
            if (_engine.IsChoicePending)
            {
                var c = _engine.PendingChoice;
                if (c.Tiles.Count > 0) return GameCommand.Choice(CrittersGameEngine.ChooseTile, c.Tiles[r.Next(c.Tiles.Count)]);
                if (c.Options.Count > 0) return GameCommand.Choice(r.Next(c.Options.Count), default(HexCoord));
                return GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord));
            }
            var me = _engine.Players[_engine.CurrentTurnPlayerIndex];
            int roll = r.Next(10);
            if (roll < 4)
            {
                var abil = _engine.GetFactionAbilities(me).Where(a => a.Available).ToList();
                if (abil.Count > 0)
                {
                    var ab = abil[r.Next(abil.Count)];
                    HexCoord t1 = default(HexCoord), t2 = default(HexCoord);
                    if (ab.Target != AbilityTarget.None) { var tg = _engine.AbilityTargets(me, ab.Id, null); if (tg.Count > 0) t1 = tg[r.Next(tg.Count)]; }
                    if (ab.Target == AbilityTarget.TwoTiles) { var tg = _engine.AbilityTargets(me, ab.Id, t1); if (tg.Count > 0) t2 = tg[r.Next(tg.Count)]; }
                    var ch = _engine.AbilityChoices(me, ab.Id, t1, t2);
                    return GameCommand.Ability(ab.Id, t1, t2, ch.Count > 1 ? r.Next(ch.Count) : 0);
                }
            }
            if (_engine.CurrentPhase == TurnPhase.MainPhase && _engine.MainPhaseActionsRemaining > 0)
            {
                var mine = _engine.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == me.PlayerIndex)).ToList();
                if (roll < 7 && mine.Count > 0)
                {
                    var from = mine[r.Next(mine.Count)];
                    var dests = _engine.LegalMoveDestinations(from.Coord);
                    if (dests.Count > 0) return GameCommand.Move(from.Coord, dests[r.Next(dests.Count)]);
                }
                if (roll == 7) return GameCommand.Make(GameCommandType.Recruit);
                if (roll == 8 && mine.Count > 0) return GameCommand.Battle(mine[r.Next(mine.Count)].Coord);
            }
            if (_engine.CurrentPhase == TurnPhase.ExcavationPhase && roll < 7)
            {
                var tiles = _engine.LegalBuildingTiles(me);
                if (tiles.Count > 0 && !_engine.UsedFactionCraftThisTurn) return GameCommand.CraftBuilding(tiles[r.Next(tiles.Count)]);
            }
            return GameCommand.Make(GameCommandType.AdvancePhase);
        }

        private void DebugFocusBusiestTile()
        {
            if (_engine == null || _engine.Players.Count == 0) return;
            var tiles = _engine.Board.Values.OrderByDescending(t => t.Units.Count + t.Tokens.Count + (t.Building != null ? 1 : 0)).ToList();
            var t0 = tiles[_debugFocusIndex++ % Mathf.Min(6, tiles.Count)];
            _boardRenderer.FocusCameraOnCoord(t0.Coord, 7f);
        }
        private int _debugShow;

        /// <summary>F12: plays one real action of the next kind (move, loot, recruit, battle) for whoever's turn it is, with
        /// the camera on it, and writes what it did to Builds/anim-debug.txt.</summary>
        private IEnumerator DebugAnimShowcase()
        {
            if (_engine == null || _engine.IsPreGame) yield break;
            _debugBusy = true;
            if (_engine.CurrentPhase == TurnPhase.MainPhase && _engine.MainPhaseActionsRemaining <= 0 && !_engine.IsChoicePending && !_engine.IsBattlePending)
            {
                _mpManager.Submit(GameCommand.Make(GameCommandType.EndTurn), GameCommandExecutor.RequiredSeat(_engine, GameCommand.Make(GameCommandType.EndTurn)));
                yield return new WaitForSeconds(0.1f);
            }
            for (int i = 0; i < 8 && _engine.CurrentPhase != TurnPhase.MainPhase && !_engine.IsChoicePending && !_engine.IsBattlePending; i++)
            {
                _mpManager.Submit(GameCommand.Make(GameCommandType.AdvancePhase), GameCommandExecutor.RequiredSeat(_engine, GameCommand.Make(GameCommandType.AdvancePhase)));
                yield return new WaitForSeconds(0.1f);
            }
            var me = _engine.Players[_engine.CurrentTurnPlayerIndex];
            var mine = _engine.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == me.PlayerIndex)).ToList();
            int kind = _debugShow++ % 4;
            GameCommand? cmd = null; HexCoord focus = default(HexCoord); string what = "nothing to do";
            if (kind == 0)
                foreach (var t in mine.OrderBy(_ => _debugRng.Next()))
                {
                    var d = _engine.LegalMoveDestinations(t.Coord).OrderByDescending(c => HexCoord.Distance(c, t.Coord)).ToList();
                    if (d.Count > 0) { cmd = GameCommand.Move(t.Coord, d[0]); focus = d[0]; what = $"move {t.Coord} -> {d[0]}"; break; }
                }
            else if (kind == 1)
            {
                var lootable = mine.Where(t => _engine.CanLootTile(t.Coord)).ToList();
                var pick = lootable.OrderByDescending(t => t.EffectiveTerrain == TileTerrainType.Forest ? 0 : 1).ThenBy(_ => _debugRng.Next())
                                   .Skip((_debugShow / 4) % Mathf.Max(1, lootable.Count)).FirstOrDefault();
                if (pick != null) { cmd = GameCommand.Loot(pick.Coord); focus = pick.Coord; what = $"loot {pick.Coord} {pick.EffectiveTerrain} {pick.Overlay}"; }
            }
            else if (kind == 2)
            {
                var b = _engine.Board.Values.FirstOrDefault(t => t.Building != null && t.Building.OwnerPlayerIndex == me.PlayerIndex);
                cmd = GameCommand.Make(GameCommandType.Recruit); focus = b != null ? b.Coord : (mine.Count > 0 ? mine[0].Coord : default(HexCoord)); what = "recruit";
            }
            else
            {
                var fight = mine.FirstOrDefault(t => t.Units.Any(u => u.OwnerPlayerIndex != me.PlayerIndex));
                if (fight == null)
                {
                    var hop = mine.SelectMany(t => _engine.LegalMoveDestinations(t.Coord).Select(d => (from: t.Coord, to: d)))
                                  .FirstOrDefault(m => _engine.Board[m.to].Units.Any(u => u.OwnerPlayerIndex != me.PlayerIndex));
                    if (_engine.Board.ContainsKey(hop.to) && _engine.Board[hop.to].Units.Any(u => u.OwnerPlayerIndex != me.PlayerIndex) && !hop.from.Equals(hop.to))
                    {
                        _boardRenderer.FocusCameraOnCoord(hop.to, 7f);
                        _mpManager.Submit(GameCommand.Move(hop.from, hop.to), GameCommandExecutor.RequiredSeat(_engine, GameCommand.Move(hop.from, hop.to)));
                        yield return new WaitForSeconds(1.5f);
                        fight = _engine.Board[hop.to];
                    }
                }
                if (fight == null && mine.Count > 0 && !_mpManager.IsOnline)
                {
                    // nobody to fight nearby: drop two enemy basic units on my busiest tile (local debug games only)
                    var host = mine.OrderByDescending(t => t.Units.Count).First();
                    var foe = _engine.Players.First(p => p.PlayerIndex != me.PlayerIndex);
                    var basic = foe.Faction.Units.First(u => !u.IsSpecialUnit);
                    _boardRenderer.FocusCameraOnCoord(host.Coord, 4.5f);
                    _engine.SpawnUnit(host.Coord, basic.Id, foe, 2, true);
                    _boardRenderer.RebuildPieces();
                    yield return new WaitForSeconds(1.2f);
                    fight = host;
                }
                if (fight != null) { cmd = GameCommand.Battle(fight.Coord); focus = fight.Coord; what = $"battle {fight.Coord}"; }
            }
            if (cmd.HasValue)
            {
                _boardRenderer.FocusCameraOnCoord(focus, 4.5f);
                yield return new WaitForSeconds(0.4f);
                _mpManager.Submit(cmd.Value, GameCommandExecutor.RequiredSeat(_engine, cmd.Value));
            }
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Builds/anim-debug.txt"),
                $"{System.DateTime.Now:HH:mm:ss} seat {me.PlayerIndex} {what} -> {(_engine.LastRejectReason ?? "ok")}\n"); } catch { }
            _debugBusy = false;
        }
    }
}
#endif
