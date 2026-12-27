using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Artwork;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Tabletop
{
    public sealed partial class TabletopView : IDisposable
    {
        private readonly VisualElement _mount;
        private readonly IMatchCommandGateway _commands;
        private readonly ILocalizationService _text;
        private readonly Func<VisibleCard, CardDefinition> _definition;
        private readonly Action _disconnect;
        private readonly VisualElement _hand;
        private readonly ScrollView _publicCards;
        private readonly VisualElement _seats;
        private readonly VisualElement _actions;
        private readonly VisualElement _piles;
        private readonly VisualElement _hover;
        private readonly VisualElement _motion;
        private readonly VisualElement _stone;
        private readonly VisualElement _combatArena;
        private readonly VisualElement _dicePanel;
        private readonly VisualElement _monsterSpecialBadge;
        private string _lastAnimatedDiceKey;
        private IVisualElementScheduledItem _resizeRender;
        private IVisualElementScheduledItem _diceAnim;
        private IVisualElementScheduledItem _torchAnim;
        private readonly Label _turn;
        private readonly Label _phase;
        private readonly Label _count;
        private readonly Label _battle;
        private readonly Label _notice;
        private readonly EventSubscription _subscription;
        private readonly Dictionary<CardInstanceId, MatchCardSelection> _distribution = new Dictionary<CardInstanceId, MatchCardSelection>();
        private readonly HashSet<CardInstanceId> _sellSelection = new HashSet<CardInstanceId>();
        private bool _postActionCharityMode;
        private readonly VisualElement _menuPopup;
        private ClientMatchState _state;
        private Button _confirm;
        private readonly VisualElement _detail;
        private readonly VisualElement _settingsHost;
        private CardInstanceId? _inspected;
        private VisibleCard[] _inventoryCards;
        private string _fingerprint;
        private long _lastMovement;

        public TabletopView(VisualElement mount, VisualTreeAsset template, IMatchCommandGateway commands,
            ILocalizationService text, IDomainEventBus events, Func<VisibleCard, CardDefinition> definition, Action disconnect)
        {
            _mount = mount;
            _commands = commands;
            _text = text;
            _definition = definition;
            _disconnect = disconnect;
            template.CloneTree(mount);
            var surface = mount.Q("table-surface");
            surface.style.backgroundImage = new StyleBackground(TableArt.Environment);
            AttachCornerTorches(surface);
            _hand = mount.Q("hand");
            _publicCards = mount.Q<ScrollView>("public-cards");
            _publicCards.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _publicCards.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _seats = mount.Q("seats");
            _detail = mount.Q("detail");
            _settingsHost = mount.Q("settings-host");
            _actions = mount.Q("turn-actions");
            _piles = mount.Q("piles");
            _hover = mount.Q("hover-card");
            _motion = mount.Q("card-motion");
            _stone = mount.Q("turn-stone");
            _combatArena = mount.Q("combat-arena");
            _dicePanel = mount.Q("dice-panel");
            _monsterSpecialBadge = mount.Q("monster-special-badge");
            _turn = mount.Q<Label>("turn");
            _phase = mount.Q<Label>("phase");
            _count = mount.Q<Label>("choice-count");
            _battle = mount.Q<Label>("combat-summary");
            _notice = mount.Q<Label>("combat-notice");
            var smallBanner = TableArt.MenuTexture("Frame_SmallBanner");
            if (smallBanner != null) _turn.style.backgroundImage = new StyleBackground(smallBanner);
            if (TableArt.TitleFont != null)
            {
                var fd = FontDefinition.FromFont(TableArt.TitleFont);
                _turn.style.unityFontDefinition = fd;
                _phase.style.unityFontDefinition = fd;
                _count.style.unityFontDefinition = fd;
                _battle.style.unityFontDefinition = fd;
                _notice.style.unityFontDefinition = fd;
            }
            mount.Q<Label>("hand-heading").text = text.Get("table_hand");
            mount.Q<Label>("public-heading").text = text.Get("table_encounter");
            _menuPopup = mount.Q("table-menu-popup");
            var settingsBtn = mount.Q<Button>("table-settings");
            settingsBtn.text = "";
            settingsBtn.tooltip = text.Get("settings_btn");
            var iconFrame = TableArt.MenuTexture("button_Default_Icon");
            if (iconFrame != null) settingsBtn.style.backgroundImage = new StyleBackground(iconFrame);
            var gearTex = TableArt.MenuTexture("icon_Settings");
            if (gearTex != null)
                settingsBtn.Add(new Image { image = gearTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore });
            settingsBtn.clicked += () =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                bool show = _menuPopup.style.display != DisplayStyle.Flex;
                _menuPopup.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (show) _menuPopup.BringToFront();
            };
            var openSettings = mount.Q<Button>("table-open-settings");
            openSettings.text = text.Get("settings_btn");
            StyleTableButton(openSettings, "btn_Default_Blue", lightText: true);
            openSettings.clicked += () =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                _menuPopup.style.display = DisplayStyle.None;
                OpenSettings();
            };
            var leave = mount.Q<Button>("leave-table");
            leave.text = text.Get("disconnect");
            StyleTableButton(leave, "btn_Default_Red", lightText: true);
            leave.clicked += () =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                _menuPopup.style.display = DisplayStyle.None;
                disconnect?.Invoke();
            };
            _subscription = events.Subscribe<ClientMatchStateChangedEvent>(OnState);
            GameSettings.Changed += OnSettingsChanged;
            _mount.RegisterCallback<GeometryChangedEvent>(OnTableGeometryChanged);
            GameAudio.EnsureStarted();
        }

        private void OnTableGeometryChanged(GeometryChangedEvent change)
        {
            if (change.newRect.size == change.oldRect.size || change.newRect.width <= 0 || _state == null) return;
            _resizeRender?.Pause();
            _resizeRender = _mount.schedule.Execute(() =>
            {
                if (_state == null) return;
                _fingerprint = null;
                Render(_state);
            });
        }

        private void OnSettingsChanged()
        {
            if (!GameSettings.ShowHoverPreview) _hover.style.display = DisplayStyle.None;
            if (_state != null)
            {
                var scope = _mount.Q<Label>("combat-scope");
                scope.style.display = DisplayStyle.None;
            }
        }

        private void OnState(in ClientMatchStateChangedEvent change) => Render(change.State);

        public void Render(ClientMatchState state)
        {
            if (state.TurnNumber == 0) { Reset(); return; }
            ClientMatchState previous = _state;
            if (previous?.TurnNumber != state.TurnNumber || previous.Phase != state.Phase || previous.View.Viewer != state.View.Viewer)
            {
                _distribution.Clear();
                _sellSelection.Clear();
                _postActionCharityMode = false;
            }
            _state = state;
            UpdateLiveTradeUi(state);
            UpdateDeathLootUi(state);
            UpdateClericRewardUi(state);
            UpdateOrcCurseUi(state);
            UpdateExtraTreasureUi(state);
            UpdateThiefRollUi(state);
            UpdateActionLog(state);
            RenderDeckDecisions(state);
            if (previous != null)
            {
                if (previous.Phase != TurnPhase.CombatSubflow && state.Phase == TurnPhase.CombatSubflow)
                    GameAudio.Play(SoundEffect.CombatStart);
                else if (state.ActivePlayer == state.View.Viewer && previous.ActivePlayer != state.View.Viewer)
                    GameAudio.Play(SoundEffect.TurnStart);

                var prevSeat = previous.Seats.FirstOrDefault(s => s.Id == state.View.Viewer);
                var currSeat = state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer);
                if (prevSeat != null && currSeat != null)
                {
                    if (currSeat.Level > prevSeat.Level) GameAudio.Play(SoundEffect.Victory);
                    else if (currSeat.Level < prevSeat.Level) GameAudio.Play(SoundEffect.BadStuff);
                }
            }
            UpdateBattle(state);
            string fingerprint = state.TurnNumber + "/" + state.Phase + "/" + state.ActivePlayer?.Value + "/" + state.View.Viewer.Value + "/" +
                state.Combat?.Stage + "/" + state.Combat?.PlayerPower + "/" + state.Combat?.MonsterPower + "/" +
                state.Combat?.Helper?.Value + ":" + state.Combat?.PendingHelper?.Value + ":" +
                state.Combat?.HelperTreasureShare + ":" + state.Combat?.PendingTreasureOffer + ":" + state.Combat?.VictoryPassedMask + ":" +
                state.Combat?.HelpRequested + ":" + string.Join(";", state.Combat?.HelpOffers.Select(o => o.Bidder.Value + "=" + o.RequestedTreasures) ?? Array.Empty<string>()) + "/" + state.Notice + "/" +
                string.Join(",", state.View.Cards.Select(c => c.Id.Value + ":" + c.Zone + ":" + c.OwnerId?.Value + ":" + c.Cursed + c.Cheated + c.HirelingCarried)) + "/" +
                string.Join(",", state.Seats.Select(s => s.Id.Value + ":" + s.Control + ":" + s.HasTakeoverVote + ":" + s.Ready + ":" + s.Gender + ":" + s.HalflingSaleAvailable + ":" + s.Level + ":" + s.GearBonus + ":" + (int)s.ActiveCurses + ":" + state.View.HandCounts.GetValueOrDefault(s.Id) + ":" + state.View.HandDoorCounts.GetValueOrDefault(s.Id) + ":" + state.View.HandTreasureCounts.GetValueOrDefault(s.Id))) + "/" +
                (state.Combat?.EscapingPlayer?.Value.ToString() ?? "") + ":" + state.Combat?.EscapeIndex + ":" + state.Combat?.Die + ":" + state.Combat?.EscapeModifier + ":" + state.Combat?.EscapeRollSucceeded + "/" +
                state.CharityExcess + "/" + _postActionCharityMode + "/" +
                string.Join(",", state.Piles.Select(p => p.Kind + ":" + p.Remaining + ":" + p.Discarded + ":" + p.Shuffle)) + "/" +
                string.Join("-", _sellSelection.OrderBy(id => id.Value).Select(id => id.Value)) + "/" +
                (state.Movements.Count == 0 ? 0 : state.Movements[state.Movements.Count - 1].Sequence);
            if (_fingerprint == fingerprint) return;
            _fingerprint = fingerprint;
            if (previous != null && previous.View.Viewer != state.View.Viewer) _motion.Clear();
            _hover.style.display = DisplayStyle.None;
            bool preparing = state.Phase == TurnPhase.CharacterPreparation;
            bool ownTurn = state.ActivePlayer == state.View.Viewer;
            _stone.style.display = preparing ? DisplayStyle.None : DisplayStyle.Flex;
            _turn.text = preparing ? _text.Get("preparation_title") : string.Format(_text.Get("table_turn"), state.TurnNumber);
            _phase.text = _text.Get("phase_" + state.Phase.ToString().ToLowerInvariant()) + "   ·   " +
                state.Seats.FirstOrDefault(s => s.Id == state.ActivePlayer)?.Name;
            _phase.enableRichText = false;
            _seats.Clear();
            int viewerIndex = state.Seats.ToList().FindIndex(s => s.Id == state.View.Viewer);
            for (int offset = 0; offset < state.Seats.Count; offset++)
            {
                var seat = state.Seats[(viewerIndex + offset) % state.Seats.Count];
                int doorCount = state.View.HandDoorCounts.TryGetValue(seat.Id, out int dc) ? dc :
                    (seat.Id == state.View.Viewer ? state.View.Cards.Count(c => c.Zone == CardZone.InHand && c.OwnerId == seat.Id && c.DeckType == CardDeckType.Door) : 0);
                int treasureCount = state.View.HandTreasureCounts.TryGetValue(seat.Id, out int tc) ? tc :
                    (seat.Id == state.View.Viewer ? state.View.Cards.Count(c => c.Zone == CardZone.InHand && c.OwnerId == seat.Id && c.DeckType == CardDeckType.Treasure) : 0);
                SeatRack(seat, offset, state.Seats.Count, state.View.HandCounts.GetValueOrDefault(seat.Id), doorCount, treasureCount, seat.Id == state.ActivePlayer);
            }
            _hand.Clear();
            _publicCards.Clear();
            _piles.Clear();
            var ownHand = state.View.Cards.Where(c => c.Zone == CardZone.InHand && c.OwnerId == state.View.Viewer).ToArray();
            int postActionExcess = ownTurn && state.Phase == TurnPhase.PostActionAndTradeGate
                ? ComputePostActionExcess(state, ownHand) : 0;
            if (postActionExcess == 0) _postActionCharityMode = false;
            if (_distribution.Count > 0)
            {
                var handIds = new HashSet<CardInstanceId>(ownHand.Select(c => c.Id));
                foreach (var staleKey in _distribution.Keys.Where(id => !handIds.Contains(id)).ToArray())
                    _distribution.Remove(staleKey);
            }
            float tableWidth = _mount.resolvedStyle.width;
            if (float.IsNaN(tableWidth) || tableWidth <= 0) tableWidth = 1920f;
            // Fan cards pivot at their bottom edge (50% 100%), so their full height
            // contributes to the rotated bounds. Reserve that overhang on both sides.
            float angleStep = Math.Min(3f, 20f / Math.Max(1, ownHand.Length - 1));
            double edgeRadians = angleStep * Math.Max(0, ownHand.Length - 1) * 0.5 * Math.PI / 180;
            float rotationInset = (float)(286f * Math.Sin(edgeRadians) + 82f * (1 - Math.Cos(edgeRadians)));
            float handLeft = Math.Max(tableWidth * 0.30f, tableWidth * 0.27f + rotationInset + 24f);
            float handRight = tableWidth - rotationInset - 24f;
            float handWidth = Math.Max(164f, handRight - handLeft);
            float spacing = Math.Min(122f, Math.Max(0f, handWidth - 164f) / Math.Max(1, ownHand.Length - 1));
            float actualSpan = Math.Max(0, ownHand.Length - 1) * spacing + 164f;
            float desiredCenter = tableWidth * 0.54f;
            float fanCenter = Math.Max(handLeft + actualSpan * 0.5f, Math.Min(handRight - actualSpan * 0.5f, desiredCenter));
            for (int index = 0; index < ownHand.Length; index++)
            {
                VisibleCard card = ownHand[index];
                VisualElement row = CardRow(_hand, card, isFan: true);
                row.AddToClassList("fan-card");
                row.userData = index;
                float centered = index - (ownHand.Length - 1) / 2f;
                float angle = centered * angleStep;
                row.style.left = new Length(fanCenter, LengthUnit.Pixel);
                row.style.marginLeft = centered * spacing - 82;
                row.style.top = 6 + Math.Abs(centered) * 2.5f;
                var fanVisual = row.Q(className: "fan-card-visual");
                if (fanVisual != null) fanVisual.style.rotate = new Rotate(Angle.Degrees(angle));
                row.RegisterCallback<PointerEnterEvent>(_ => Raise(row, card, angle, true));
                row.RegisterCallback<PointerLeaveEvent>(_ => Raise(row, card, angle, false));
                row.RegisterCallback<FocusInEvent>(_ => Raise(row, card, angle, true));
                row.RegisterCallback<FocusOutEvent>(_ => Raise(row, card, angle, false));
                VisualElement cardActionHost = fanVisual ?? row;
                if ((state.CharityExcess > 0 || (postActionExcess > 0 && _postActionCharityMode)) && ownTurn)
                    AddRecipient(row, card, state);
                else if (preparing)
                {
                    var actions = new VisualElement();
                    actions.AddToClassList("fan-card-actions");
                    AddPreparationCardActions(actions, card, state);
                    if (actions.childCount > 0) cardActionHost.Add(actions);
                }
                else if (ownTurn && state.Phase is TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor
                             or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate)
                {
                    var actions = new VisualElement();
                    actions.AddToClassList("fan-card-actions");
                    var def = _definition(card);
                    if (def?.Category == CardCategory.Equipment)
                    {
                        AddButton(actions, "table_equip", () => Send(MatchCommandKind.Equip, card.Id));
                        AddButton(actions, "table_stow", () => Send(MatchCommandKind.Stow, card.Id));
                    }
                    if ((def?.GoldValue ?? 0) > 0 && !card.Cursed)
                    {
                        int gold = def.GoldValue.Value;
                        bool isSel = _sellSelection.Contains(card.Id);
                        row.EnableInClassList("sell-selected", isSel);
                        actions.Add(new Button(() =>
                        {
                            GameAudio.Play(SoundEffect.UiClick);
                            if (_sellSelection.Contains(card.Id)) _sellSelection.Remove(card.Id);
                            else _sellSelection.Add(card.Id);
                            _fingerprint = null;
                            Render(_state);
                        })
                        {
                            name = "card-sell-" + card.Id.Value,
                            text = string.Format(_text.Get(isSel ? "card_sell_remove" : "card_sell_add"), gold)
                        });
                    }
                    if (IsIdentity(def))
                        AddButton(actions, "table_identity", () => PlayIdentityFromHand(card, def, state));
                    if (state.Phase == TurnPhase.LookForTroubleOrLootTheRoom && def?.Category == CardCategory.Monster)
                        AddButton(actions, "table_look_for_trouble", () => Send(MatchCommandKind.LookForTrouble, card.Id));
                    if (IsSupportedCurseDef(def))
                        AddButton(actions, "table_play_curse", () => OpenCurseTargetModal(card));
                    if (def?.Category == CardCategory.GoUpLevel)
                        AddGoUpLevelButton(actions, card, def, state);
                    if (def?.SpecialHandlerId == "help_me_out_here" &&
                        state.Combat != null &&
                        state.Combat.Stage == CombatStage.Decision &&
                        (state.Combat.Owner == state.View.Viewer || state.Combat.Helper == state.View.Viewer) &&
                        !state.Combat.CanWin)
                    {
                        actions.Add(new Button(() => OpenHelpMeOutModal(card, state))
                        {
                            name = "combat-help-me-out",
                            text = _text.Get("combat_help_me_out")
                        });
                    }
                    if (def?.SpecialHandlerId == "hireling")
                        AddButton(actions, "table_play_hireling", () => Send(MatchCommandKind.PlayHireling, card.Id));
                    if (def?.SpecialHandlerId == "garage_sale")
                        AddButton(actions, "table_play_garage_sale", () => OpenGarageSaleModal(card));
                    AddPaket21GeneralActions(actions, card, def, state, ownTurn);
                    if (def?.SpecialHandlerId == "cheat_attach_to_item")
                        AddButton(actions, "table_attach_cheat", () => OpenItemTargetModal(card, MatchCommandKind.AttachCheat, includeBackpack: true));
                    if (def?.Category == CardCategory.ItemEnhancer)
                        AddButton(actions, "table_attach_enhancer", () => OpenItemTargetModal(card, MatchCommandKind.AttachEnhancer, includeBackpack: false));
                    if (def?.TimingWindow == CardTimingWindow.AnytimeCurseCancel && state.View.Cards.Any(c => c.Cursed))
                        AddButton(actions, "table_cleanse_item", () => OpenCursedTargetModal(card));
                    if (def?.Category == CardCategory.Equipment &&
                        state.View.Cards.Any(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                            _definition(c)?.SpecialHandlerId == "hireling"))
                        AddButton(actions, "table_assign_hireling", () => Send(MatchCommandKind.AssignHirelingItem, card.Id));
                    AddPaket21CombatActions(actions, card, def, state);
                    if (actions.childCount > 0) cardActionHost.Add(actions);
                }
                else if (state.Phase == TurnPhase.CombatSubflow && state.Combat != null &&
                         state.Combat.Stage is CombatStage.Decision or CombatStage.VictoryWindow)
                {
                    var def = _definition(card);
                    var actions = new VisualElement();
                    actions.AddToClassList("fan-card-actions");
                    if (IsSupportedCurseDef(def))
                        AddButton(actions, "table_play_curse", () => OpenCurseTargetModal(card));
                    if (def?.Category == CardCategory.GoUpLevel)
                        AddGoUpLevelButton(actions, card, def, state);
                    if (def?.SpecialHandlerId == "help_me_out_here" &&
                        state.Combat != null &&
                        state.Combat.Stage == CombatStage.Decision &&
                        (state.Combat.Owner == state.View.Viewer || state.Combat.Helper == state.View.Viewer) &&
                        !state.Combat.CanWin)
                    {
                        actions.Add(new Button(() => OpenHelpMeOutModal(card, state))
                        {
                            name = "combat-help-me-out",
                            text = _text.Get("combat_help_me_out")
                        });
                    }
                    if (def != null && def.Category == CardCategory.Enhancer && def.EnhancerData != null && string.IsNullOrEmpty(def.SpecialHandlerId))
                    {
                        int d = def.EnhancerData.MonsterLevelDelta;
                        string deltaText = d >= 0 ? "+" + d : d.ToString();
                        var btn = new Button(() => SendCombatCard(card.Id, 1))
                        {
                            name = "combat-enhance-monster",
                            text = string.Format(_text.Get("combat_enhance_monster"), deltaText)
                        };
                        actions.Add(btn);
                    }
                    else if (def != null && def.Category == CardCategory.Enhancer && def.SpecialHandlerId == "mommy_spawn_twin_plus_10")
                    {
                        var activeMonster = state.View.Cards.FirstOrDefault(c => c.Id == state.Combat.Monster);
                        int baseLv = activeMonster.Id.Value != 0 ? (_definition(activeMonster)?.MonsterData?.MonsterLevel ?? 99) : 99;
                        bool isBaby = state.View.Cards.Any(c => c.Zone == CardZone.InCombat && c.CardId == "base_baby");
                        if (baseLv <= 5 || isBaby)
                        {
                            actions.Add(new Button(() => SendCombatCard(card.Id, 1))
                            {
                                name = "combat-enhance-monster",
                                text = string.Format(_text.Get("combat_play_mommy"), baseLv + 10)
                            });
                        }
                    }
                    else if (def != null && def.Category == CardCategory.Enhancer && def.SpecialHandlerId == "mate_clone_monster")
                    {
                        actions.Add(new Button(() => SendCombatCard(card.Id, 1))
                        {
                            name = "combat-enhance-monster",
                            text = string.Format(_text.Get("combat_play_mate"), state.Combat.MonsterPower)
                        });
                    }
                    else if (def != null && def.Category == CardCategory.Special && def.SpecialHandlerId == "wandering_monster_add")
                    {
                        var handMonsters = state.View.Cards
                            .Where(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.InHand &&
                                _definition(c)?.Category == CardCategory.Monster)
                            .ToArray();
                        if (handMonsters.Length > 0)
                        {
                            actions.Add(new Button(() =>
                            {
                                if (handMonsters.Length == 1)
                                {
                                    GameAudio.Play(SoundEffect.CombatStart);
                                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, card.Id, handMonsters[0].Id, value: 1));
                                }
                                else
                                {
                                    OpenWanderingMonsterModal(card, handMonsters);
                                }
                            })
                            {
                                name = "combat-wandering-monster",
                                text = _text.Get("combat_wandering_monster")
                            });
                        }
                    }
                    else if (def != null && def.Category == CardCategory.Monster && def.Tags.IsUndead &&
                        HasUndeadCombatMonster(state))
                    {
                        actions.Add(new Button(() =>
                        {
                            GameAudio.Play(SoundEffect.CombatStart);
                            _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, card.Id, value: 1));
                        })
                        {
                            name = "combat-add-undead",
                            text = "Yaşayan Ölü Ekle"
                        });
                    }
                    else if (def != null && def.Category == CardCategory.OneShot && def.TimingWindow == CardTimingWindow.AnyCombat)
                    {
                        if (def.SpecialHandlerId == "doppelganger_double_solo_power" && state.Combat.Owner == state.View.Viewer)
                        {
                            actions.Add(new Button(() => SendCombatCard(card.Id, 0))
                            {
                                name = "combat-double-power",
                                text = _text.Get("combat_double_power")
                            });
                        }
                        else if (def.SpecialHandlerId == "yuppie_water_per_elf_plus_2")
                        {
                            actions.Add(new Button(() => SendCombatCard(card.Id, 0))
                            {
                                name = "combat-boost-player",
                                text = _text.Get("combat_play_player")
                            });
                        }
                        else if (def.Bonus != null && def.Bonus.BaseBonus > 0 &&
                                 (string.IsNullOrEmpty(def.SpecialHandlerId) || def.SpecialHandlerId == "potion_of_halitosis_instakill_nose"))
                        {
                            int b = def.Bonus.BaseBonus;
                            actions.Add(new Button(() => SendCombatCard(card.Id, 0))
                            {
                                name = "combat-boost-player",
                                text = string.Format(_text.Get("combat_boost_player"), b)
                            });
                            actions.Add(new Button(() => SendCombatCard(card.Id, 1))
                            {
                                name = "combat-boost-monster",
                                text = string.Format(_text.Get("combat_boost_monster"), b)
                            });
                        }
                    }
                    AddPaket21CombatActions(actions, card, def, state);
                    if (actions.childCount > 0) row.Add(actions);
                }
                else if (!ownTurn && state.Phase is TurnPhase.StartOfTurnPrep or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate)
                {
                    var def = _definition(card);
                    var actions = new VisualElement();
                    actions.AddToClassList("fan-card-actions");
                    if (IsSupportedCurseDef(def))
                        AddButton(actions, "table_play_curse", () => OpenCurseTargetModal(card));
                    if (def?.Category == CardCategory.GoUpLevel)
                        AddGoUpLevelButton(actions, card, def, state);
                    if (def?.SpecialHandlerId == "help_me_out_here" &&
                        state.Combat != null &&
                        state.Combat.Stage == CombatStage.Decision &&
                        (state.Combat.Owner == state.View.Viewer || state.Combat.Helper == state.View.Viewer) &&
                        !state.Combat.CanWin)
                    {
                        actions.Add(new Button(() => OpenHelpMeOutModal(card, state))
                        {
                            name = "combat-help-me-out",
                            text = _text.Get("combat_help_me_out")
                        });
                    }
                    if (def?.SpecialHandlerId == "hireling")
                        AddButton(actions, "table_play_hireling", () => Send(MatchCommandKind.PlayHireling, card.Id));
                    if (def?.SpecialHandlerId == "garage_sale")
                        AddButton(actions, "table_play_garage_sale", () => OpenGarageSaleModal(card));
                    AddPaket21GeneralActions(actions, card, def, state, ownTurn);
                    if (def?.SpecialHandlerId == "cheat_attach_to_item")
                        AddButton(actions, "table_attach_cheat", () => OpenItemTargetModal(card, MatchCommandKind.AttachCheat, includeBackpack: true));
                    if (def?.Category == CardCategory.ItemEnhancer)
                        AddButton(actions, "table_attach_enhancer", () => OpenItemTargetModal(card, MatchCommandKind.AttachEnhancer, includeBackpack: false));
                    if (def?.TimingWindow == CardTimingWindow.AnytimeCurseCancel && state.View.Cards.Any(c => c.Cursed))
                        AddButton(actions, "table_cleanse_item", () => OpenCursedTargetModal(card));
                    if (def?.Category == CardCategory.Equipment &&
                        state.View.Cards.Any(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                            _definition(c)?.SpecialHandlerId == "hireling"))
                        AddButton(actions, "table_assign_hireling", () => Send(MatchCommandKind.AssignHirelingItem, card.Id));
                    AddPaket21CombatActions(actions, card, def, state);
                    if (actions.childCount > 0) row.Add(actions);
                }
                else if (!ownTurn && state.Phase is TurnPhase.KickOpenTheDoor or TurnPhase.Charity)
                {
                    var def = _definition(card);
                    if (IsSupportedCurseDef(def))
                    {
                        var actions = new VisualElement();
                        actions.AddToClassList("fan-card-actions");
                        AddButton(actions, "table_play_curse", () => OpenCurseTargetModal(card));
                        row.Add(actions);
                    }
                }
            }
            bool inCombatPhase = state.Phase == TurnPhase.CombatSubflow;
            _publicCards.parent?.EnableInClassList("combat-encounter", inCombatPhase);
            var nonOwnedTableCards = state.View.Cards.Where(c => c.Zone is CardZone.InCombat or CardZone.RevealedOnTable or CardZone.Resolving).ToArray();
            if (inCombatPhase)
            {
                var playerBonuses = nonOwnedTableCards.Where(c => c.Zone == CardZone.InCombat &&
                    _definition(c)?.Category != CardCategory.Monster && c.OwnerId.HasValue).ToArray();
                var monsters = nonOwnedTableCards.Where(c => c.Zone == CardZone.InCombat &&
                    _definition(c)?.Category == CardCategory.Monster).ToArray();
                var monsterBonuses = nonOwnedTableCards.Where(c => c.Zone == CardZone.InCombat &&
                    _definition(c)?.Category != CardCategory.Monster && !c.OwnerId.HasValue).ToArray();
                var otherRevealed = nonOwnedTableCards.Where(c => c.Zone != CardZone.InCombat).ToArray();

                var battlefield = new VisualElement { name = "combat-battlefield" };
                battlefield.AddToClassList("combat-battlefield");
                if (playerBonuses.Length > 0)
                    battlefield.Add(BuildCombatBonusColumn("combat-player-bonuses", "Oyuncu +", playerBonuses, isPlayer: true));
                var monstersRow = new VisualElement { name = "combat-monsters-row" };
                monstersRow.AddToClassList("combat-monsters-row");
                if (monsters.Length >= 2) monstersRow.AddToClassList("combat-monsters-multi");
                foreach (var m in monsters)
                {
                    var mRow = CardRow(monstersRow, m);
                    mRow.AddToClassList("encounter-card");
                    if (monsters.Length >= 2) mRow.AddToClassList("encounter-card-compact");
                }
                battlefield.Add(monstersRow);
                if (monsterBonuses.Length > 0)
                    battlefield.Add(BuildCombatBonusColumn("combat-monster-bonuses", "Canavar +", monsterBonuses, isPlayer: false));
                _publicCards.Add(battlefield);
                foreach (var rev in otherRevealed)
                {
                    var revRow = CardRow(_publicCards, rev);
                    revRow.AddToClassList("encounter-card");
                }
            }
            foreach (VisibleCard card in state.View.Cards.Where(c => c.Zone is CardZone.Equipped or CardZone.InBackpack or
                         CardZone.InCombat or CardZone.RevealedOnTable or CardZone.Resolving))
            {
                bool owned = card.OwnerId.HasValue && card.Zone is CardZone.Equipped or CardZone.InBackpack;
                if (owned)
                {
                    string section = card.Zone == CardZone.InBackpack ? "bag" :
                        IsIdentity(_definition(card)) ? "identity" : "gear";
                    VisualElement parent = _seats.Q(section + "-" + card.OwnerId.Value.Value);
                    bool hideOverflow = false;
                    if (parent is ScrollView sv)
                    {
                        int maxVisible = card.OwnerId.Value == state.View.Viewer ? 2 : 1;
                        hideOverflow = sv.contentContainer.childCount >= maxVisible;
                    }
                    var row = InventoryTile(parent, card);
                    if (hideOverflow) row.style.display = DisplayStyle.None;
                    if (card.Zone == CardZone.InBackpack) row.AddToClassList("backpack");
                    if (card.OwnerId == state.View.Viewer &&
                        (preparing || (ownTurn && state.Phase is TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor
                            or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate)) &&
                        card.Zone == CardZone.InBackpack)
                        AddButton(row, "table_equip", () => Send(MatchCommandKind.Equip, card.Id));
                    continue;
                }
                if (inCombatPhase) continue;
                var encounterRow = CardRow(_publicCards, card);
                encounterRow.AddToClassList("encounter-card");
                if (state.Phase == TurnPhase.DeathLooting && card.Zone == CardZone.RevealedOnTable &&
                    (!state.DeathLootPicker.HasValue || state.DeathLootPicker == state.View.Viewer))
                    AddButton(encounterRow, "table_take_loot", () => Send(MatchCommandKind.TakeDeathLoot, card.Id));
            }
            foreach (PublicPileState pile in state.Piles) AddPile(pile);
            if (_publicCards.contentContainer.childCount == 0)
                _publicCards.Add(new Label(_text.Get("table_empty")));
            _actions.Clear();
            AddLiveTradeDeliveryButton(state);
            if (state.PendingExtraSplit != null)
                _actions.Add(new Button(() => { _shownExtraSplitRevision = 0; UpdateExtraTreasureUi(_state); })
                    { name = "reopen-extra-split", text = "İlave Hazine Kararı" });
            if (state.PendingThiefRoll != null)
                _actions.Add(new Button(() => { _shownThiefRollRevision = 0; UpdateThiefRollUi(_state); })
                    { name = "reopen-thief-roll", text = "Hırsızlık Zarı Kararı" });
            if (state.PendingOrcCurse != null)
                _actions.Add(new Button(() => { _shownOrcCurseRevision = 0; UpdateOrcCurseUi(_state); })
                    { name = "reopen-orc-curse", text = "Gelen Lanet Kararı" });
            if (state.Phase == TurnPhase.DeathLooting)
            {
                string victimName = state.Seats.FirstOrDefault(s => s.Id == state.DeathLootVictim)?.Name ?? "Oyuncu";
                string pickerName = state.Seats.FirstOrDefault(s => s.Id == state.DeathLootPicker)?.Name ?? "—";
                var lootLbl = new Label($"Ölüm Yağması: {victimName} — Sıradaki: {pickerName}") { name = "death-loot-status", enableRichText = false };
                lootLbl.style.color = new Color(1f, 0.85f, 0.45f);
                lootLbl.style.marginRight = 8;
                _actions.Add(lootLbl);
            }
            // Ensure any dynamically added action buttons get Munchkin styling right after render.
            _actions.schedule.Execute(() =>
            {
                foreach (var child in _actions.Children())
                {
                    if (child is Button b && !b.ClassListContains("munchkin-table-btn"))
                        StyleTableButton(b, "btn_Default_Gold_Large", lightText: false);
                }
            });
            _confirm = null;
            _count.text = "";
            if (_inspected.HasValue && !state.View.Cards.Any(c => c.Id == _inspected.Value)) CloseDetail();
            if (_inventoryCards != null && _inventoryCards.Any(old => !state.View.Cards.Any(card =>
                    card.Id == old.Id && card.Zone == old.Zone && card.OwnerId == old.OwnerId))) CloseDetail();
            if (preparing) AddPreparationControls(state);
            if (state.Phase == TurnPhase.KickOpenTheDoor && !ownTurn)
            {
                var revealed = state.View.Cards.FirstOrDefault(c => c.Zone == CardZone.RevealedOnTable);
                var revDef = revealed.Id.Value != 0 ? _definition(revealed) : null;
                if (revDef != null && (revDef.CardId == "db_new_edition_rules" || revDef.SpecialHandlerId == "curse_new_edition_rules"))
                {
                    var doorRing = ownHand.FirstOrDefault(c => _definition(c)?.SpecialHandlerId == "cancel_any_curse");
                    if (doorRing.Id.Value != 0)
                    {
                        _actions.Add(new Button(() =>
                        {
                            GameAudio.Play(SoundEffect.CardPlay);
                            _commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, doorRing.Id));
                        }) { name = "door-cancel-wishing-ring", text = "Dilek Yüzüğü ile İptal Et" });
                    }
                    bool isViewerOrc = state.View.Cards.Any(c =>
                        c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                        _definition(c)?.SpecialHandlerId == "race_orc");
                    int viewerLv = state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer)?.Level ?? 1;
                    if (isViewerOrc && viewerLv > 1)
                    {
                        _actions.Add(new Button(() =>
                        {
                            GameAudio.Play(SoundEffect.CardPlay);
                            _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility,
                                value: (int)ClassAbilityKind.OrcSacrificeLevel));
                        }) { name = "orc-cancel-curse", text = _text.Get("p22_orc_cancel_curse") });
                    }
                }
            }
            if (ownTurn)
            {
                switch (state.Phase)
                {
                    case TurnPhase.StartOfTurnPrep:
                        AddClericResurrectButton(state, ownHand, isKick: true);
                        AddInlineSellControls(state);
                        break;
                    case TurnPhase.KickOpenTheDoor:
                        var revealed = state.View.Cards.FirstOrDefault(c => c.Zone == CardZone.RevealedOnTable);
                        var revDef = revealed.Id.Value != 0 ? _definition(revealed) : null;
                        string doorKey = revDef != null && (revDef.Category == CardCategory.Curse || revDef.SpecialHandlerId == "divine_intervention")
                            ? "resolve_door_curse" : "resolve_door_take_hand";
                        _actions.Add(new Button(() =>
                        {
                            if (revDef != null && revDef.Category == CardCategory.Curse && CurseTargetRules.RequiresCardTarget(revDef))
                                OpenDoorCurseChoiceModal(revealed);
                            else
                                Send(MatchCommandKind.ResolveDoor);
                        }) { name = "resolve_door", text = _text.Get(doorKey) });
                        if (revDef != null && revDef.Category == CardCategory.Curse)
                        {
                            var doorRing = ownHand.FirstOrDefault(c => _definition(c)?.SpecialHandlerId == "cancel_any_curse");
                            if (doorRing.Id.Value != 0)
                            {
                                _actions.Add(new Button(() =>
                                {
                                    GameAudio.Play(SoundEffect.CardPlay);
                                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, doorRing.Id));
                                }) { name = "door-cancel-wishing-ring", text = "Dilek Yüzüğü ile İptal Et" });
                            }
                        }
                        bool isViewerOrc = state.View.Cards.Any(c =>
                            c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                            _definition(c)?.SpecialHandlerId == "race_orc");
                        int viewerLv = state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer)?.Level ?? 1;
                        if (revDef != null && revDef.Category == CardCategory.Curse && isViewerOrc && viewerLv > 1)
                        {
                            _actions.Add(new Button(() =>
                            {
                                GameAudio.Play(SoundEffect.CardPlay);
                                _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility,
                                    value: (int)ClassAbilityKind.OrcSacrificeLevel));
                            }) { name = "orc-cancel-curse", text = _text.Get("p22_orc_cancel_curse") });
                        }
                        AddInlineSellControls(state);
                        break;
                    case TurnPhase.LookForTroubleOrLootTheRoom:
                        Action("loot_room", MatchCommandKind.LootRoom);
                        AddInlineSellControls(state);
                        break;
                    case TurnPhase.PostActionAndTradeGate:
                        if (postActionExcess > 0)
                        {
                            if (_postActionCharityMode)
                            {
                                _confirm = AddButton(_actions, "submit_charity", () =>
                                {
                                    if (_commands.TrySend(new MatchCommand(MatchCommandKind.Charity, cards: _distribution.Values)))
                                    {
                                        _postActionCharityMode = false;
                                        _distribution.Clear();
                                    }
                                });
                                _actions.Add(new Button(() =>
                                {
                                    _postActionCharityMode = false;
                                    _distribution.Clear();
                                    _fingerprint = null;
                                    Render(_state);
                                }) { name = "cancel_post_charity", text = "İptal" });
                                UpdateChoiceCount();
                            }
                            else
                            {
                                var donateBtn = new Button(() =>
                                {
                                    GameAudio.Play(SoundEffect.UiClick);
                                    _postActionCharityMode = true;
                                    _distribution.Clear();
                                    _fingerprint = null;
                                    Render(_state);
                                }) { name = "open_post_charity", text = $"Bağış Yap ({postActionExcess} fazla)" };
                                _actions.Add(donateBtn);
                            }
                        }
                        var endTurnBtn = new Button(() => Send(MatchCommandKind.EndTurn))
                        {
                            name = "end_turn",
                            text = _text.Get("end_turn")
                        };
                        if (postActionExcess > 0)
                        {
                            endTurnBtn.SetEnabled(false);
                            endTurnBtn.tooltip = "Önce elindeki fazla kartları oyna, sat veya bağışla (5 / Cüce 6 kart sınırı).";
                        }
                        _actions.Add(endTurnBtn);
                        AddInlineSellControls(state);
                        break;
                    case TurnPhase.CombatSubflow:
                        if (state.Combat?.Stage == CombatStage.Decision)
                        {
                            var win = AddButton(_actions, "combat_victory", () => _commands.TrySend(
                                new MatchCommand(MatchCommandKind.ClaimCombatVictory, value: _state.Combat.EncounterId)));
                            win.SetEnabled(state.Combat.CanWin);
                            var escape = AddButton(_actions, "combat_escape", () => _commands.TrySend(
                                new MatchCommand(MatchCommandKind.RunAway, value: _state.Combat.EncounterId)));
                            escape.SetEnabled(!state.Combat.CanWin);
                            if (state.Combat.CanWin) escape.tooltip = "Kazanan savaşta gönüllü kaçış yapılamaz.";

                            if (!state.Combat.Helper.HasValue)
                            {
                                if (!state.Combat.HelpRequested && !state.Combat.PendingHelper.HasValue)
                                {
                                    var askBtn = new Button(() =>
                                    {
                                        GameAudio.Play(SoundEffect.UiClick);
                                        _commands.TrySend(new MatchCommand(MatchCommandKind.OfferCombatHelp));
                                    }) { name = "combat-ask-help", text = _text.Get("combat_ask_help") };
                                    askBtn.style.marginLeft = 8;
                                    _actions.Add(askBtn);
                                }
                                else if (state.Combat.HelpRequested)
                                {
                                    if (state.Combat.HelpOffers.Count == 0)
                                    {
                                        var waitLbl = new Label(_text.Get("combat_help_waiting_bids")) { name = "combat-help-waiting" };
                                        waitLbl.style.marginLeft = 10;
                                        waitLbl.style.color = new Color(1f, 0.88f, 0.55f);
                                        _actions.Add(waitLbl);
                                    }
                                    else
                                    {
                                        foreach (var offer in state.Combat.HelpOffers)
                                        {
                                            var bidderSeat = state.Seats.FirstOrDefault(s => s.Id == offer.Bidder);
                                            if (bidderSeat == null) continue;
                                            var bidId = offer.Bidder;
                                            var acceptBid = new Button(() =>
                                            {
                                                GameAudio.Play(SoundEffect.Equip);
                                                _commands.TrySend(new MatchCommand(MatchCommandKind.RespondCombatHelp,
                                                    target: bidId, value: 1));
                                            })
                                            {
                                                name = "accept-bid-" + bidId.Value,
                                                text = string.Format(_text.Get("combat_help_accept_bid"),
                                                    bidderSeat.Name, bidderSeat.Level + bidderSeat.GearBonus, offer.RequestedTreasures)
                                            };
                                            _actions.Add(acceptBid);
                                        }
                                    }
                                }
                                else if (state.Combat.PendingHelper.HasValue)
                                {
                                    string targetName = state.Seats.FirstOrDefault(s => s.Id == state.Combat.PendingHelper.Value)?.Name ?? "";
                                    var pendingLbl = new Label(string.Format(_text.Get("combat_help_pending"), targetName)) { name = "combat-help-pending" };
                                    pendingLbl.style.marginLeft = 10;
                                    pendingLbl.style.color = new Color(1f, 0.88f, 0.55f);
                                    _actions.Add(pendingLbl);
                                }

                                bool hasKneepads = state.View.Cards.Any(c =>
                                    c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped && !c.Cursed &&
                                    _definition(c)?.SpecialHandlerId == "kneepads_of_allure_forced_helper_elf_can_win_owner_cannot");
                                if (hasKneepads)
                                {
                                    int myLv = state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer)?.Level ?? 1;
                                    var kpTargets = state.Seats.Where(s => s.Id != state.View.Viewer && !s.Dead && s.Level > myLv).ToArray();
                                    if (kpTargets.Length > 0)
                                    {
                                        var kpBtn = new Button(() =>
                                        {
                                            GameAudio.Play(SoundEffect.CardPlay);
                                            if (kpTargets.Length == 1)
                                                _commands.TrySend(new MatchCommand(MatchCommandKind.OfferCombatHelp, target: kpTargets[0].Id, value: 0));
                                            else
                                                OpenKneepadsTargetPicker(kpTargets);
                                        }) { name = "kneepads-force-help", text = "Cezbedici Dizlikler (Zorla Yardım)" };
                                        kpBtn.style.marginLeft = 6;
                                        _actions.Add(kpBtn);
                                    }
                                }
                            }
                        }
                        break;
                    case TurnPhase.Charity:
                        _confirm = AddButton(_actions, "submit_charity", () => _commands.TrySend(
                            new MatchCommand(MatchCommandKind.Charity, cards: _distribution.Values)));
                        UpdateChoiceCount();
                        break;
                }
            }
            else if (state.Phase == TurnPhase.CombatSubflow && state.Combat?.Stage == CombatStage.Decision &&
                     state.Combat.HelpRequested && !state.Combat.Helper.HasValue &&
                     !(state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer)?.Dead ?? true))
            {
                var myOffer = state.Combat.HelpOffers.FirstOrDefault(o => o.Bidder == state.View.Viewer);
                if (myOffer.Bidder.Value == 0)
                {
                    string ownerName = state.Seats.FirstOrDefault(s => s.Id == state.Combat.Owner)?.Name ?? "Oyuncu";
                    var prompt = new Label(string.Format(_text.Get("combat_help_open_prompt"), ownerName));
                    prompt.style.marginRight = 6;
                    prompt.style.color = new Color(1f, 0.92f, 0.65f);
                    _actions.Add(prompt);
                    var shareChoices = Enumerable.Range(0, state.Combat.Treasures + 1)
                        .Select(t => string.Format(_text.Get("combat_help_treasure_fmt"), t)).ToList();
                    var bidDd = new DropdownField(shareChoices, Math.Min(1, state.Combat.Treasures)) { name = "help-bid-treasures" };
                    bidDd.style.minWidth = 96;
                    bidDd.style.marginRight = 4;
                    _actions.Add(bidDd);
                    _actions.Add(new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.UiClick);
                        int share = Math.Clamp(bidDd.index, 0, state.Combat.Treasures);
                        _commands.TrySend(new MatchCommand(MatchCommandKind.OfferCombatHelp,
                            target: state.Combat.Owner, value: share));
                    }) { name = "combat-send-bid", text = _text.Get("combat_help_send_offer") });
                }
                else
                {
                    var sentLbl = new Label(string.Format(_text.Get("combat_help_sent_bid"), myOffer.RequestedTreasures)) { name = "combat-sent-bid" };
                    sentLbl.style.color = new Color(0.65f, 1f, 0.72f);
                    _actions.Add(sentLbl);
                }
            }
            else if (state.Phase == TurnPhase.CombatSubflow && state.Combat?.Stage == CombatStage.Decision &&
                     state.Combat.PendingHelper == state.View.Viewer)
            {
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.Equip);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.RespondCombatHelp, value: 1));
                })
                {
                    name = "combat-accept-help",
                    text = string.Format(_text.Get("combat_accept_help"), state.Combat.PendingTreasureOffer)
                });
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.UiClick);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.RespondCombatHelp, value: 0));
                })
                {
                    name = "combat-decline-help",
                    text = _text.Get("combat_decline_help")
                });
            }
            else if (state.Phase == TurnPhase.CombatSubflow &&
                     state.Combat?.Stage is CombatStage.VictoryWindow or CombatStage.EscapeWindow &&
                     state.Combat.Owner != state.View.Viewer && state.Combat.Helper != state.View.Viewer &&
                     !(state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer)?.Dead ?? true))
            {
                int mySeatIdx = state.Seats.ToList().FindIndex(s => s.Id == state.View.Viewer);
                if (!state.Combat.HasPassedVictory(mySeatIdx))
                {
                    string ownerName = state.Seats.FirstOrDefault(s => s.Id == state.Combat.Owner)?.Name ?? "Oyuncu";
                    string promptKey = state.Combat.Stage == CombatStage.EscapeWindow
                        ? "combat_escape_intervene_prompt" : "combat_intervene_prompt";
                    var banner = new VisualElement { name = "combat-intervene-banner" };
                    banner.style.flexDirection = FlexDirection.Row;
                    banner.style.alignItems = Align.Center;
                    var prompt = new Label(string.Format(_text.Get(promptKey), ownerName));
                    prompt.style.marginRight = 8;
                    prompt.style.color = new Color(1f, 0.92f, 0.65f);
                    banner.Add(prompt);
                    banner.Add(new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.CombatStart);
                        _commands.TrySend(new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 1));
                        OpenInterveneModal(state);
                    }) { name = "combat-intervene", text = _text.Get("combat_intervene") });
                    banner.Add(new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.UiClick);
                        _commands.TrySend(new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 0));
                    }) { name = "combat-continue", text = _text.Get("combat_continue") });
                    _actions.Add(banner);
                }
                else
                {
                    var wait = new Label(_text.Get("combat_passed_wait")) { name = "combat-passed-wait" };
                    wait.style.color = new Color(0.85f, 0.9f, 0.95f);
                    _actions.Add(wait);
                }
            }
            if (state.Phase == TurnPhase.CombatSubflow && state.Combat != null)
            {
                AddClassAbilityControls(state, ownHand);
                if (state.Combat.Stage == CombatStage.EscapeWindow)
                    AddDiceActionControls(state, ownHand);
            }
            else if (state.Phase is not (TurnPhase.CharacterPreparation or TurnPhase.DeathLooting or TurnPhase.MatchWon))
            {
                AddOutOfCombatTradeAndThiefControls(state, ownHand);
            }
            AddMandatoryChoiceButtons(state);
            if (state.Phase == TurnPhase.MatchWon)
                ShowVictoryScreen(state);
            AnimateChanges(state);
        }

        private void AddPreparationCardActions(VisualElement actions, VisibleCard card, ClientMatchState state)
        {
            var def = _definition(card);
            if (IsIdentity(def))
                AddButton(actions, "table_identity", () => PlayIdentityFromHand(card, def, state));
            if (def?.Category == CardCategory.Equipment)
            {
                AddButton(actions, "table_equip", () => Send(MatchCommandKind.Equip, card.Id));
                AddButton(actions, "table_stow", () => Send(MatchCommandKind.Stow, card.Id));
                if (state.View.Cards.Any(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                    _definition(c)?.SpecialHandlerId == "hireling"))
                    AddButton(actions, "table_assign_hireling", () => Send(MatchCommandKind.AssignHirelingItem, card.Id));
            }
            if (def?.SpecialHandlerId == "hireling")
                AddButton(actions, "table_play_hireling", () => Send(MatchCommandKind.PlayHireling, card.Id));
            if (def?.SpecialHandlerId == "cheat_attach_to_item")
                AddButton(actions, "table_attach_cheat", () => OpenItemTargetModal(card, MatchCommandKind.AttachCheat, includeBackpack: true));
            if (def?.Category == CardCategory.ItemEnhancer)
                AddButton(actions, "table_attach_enhancer", () => OpenItemTargetModal(card, MatchCommandKind.AttachEnhancer, includeBackpack: false));
            if (def?.CardId == "base_really_impressive_title")
                AddButton(actions, "p21_title_equip", () => Send(MatchCommandKind.PlaySpecialCard, card.Id));
            if (def?.Category == CardCategory.GoUpLevel)
                AddGoUpLevelButton(actions, card, def, state);
        }

        private void AddPreparationControls(ClientMatchState state)
        {
            var self = state.Seats.First(seat => seat.Id == state.View.Viewer);
            _actions.Add(new Label(string.Format(_text.Get("preparation_status"),
                state.Seats.Count(seat => seat.Ready), state.Seats.Count))
                { name = "preparation-status" });
            var ready = new Button(() =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                _commands.TrySend(new MatchCommand(MatchCommandKind.SetReady, value: self.Ready ? 0 : 1));
            })
            {
                name = "preparation-ready",
                text = _text.Get(self.Ready ? "preparation_unready" : "preparation_ready")
            };
            ready.tooltip = _text.Get("preparation_hint");
            _actions.Add(ready);
        }

        private void UpdateBattle(ClientMatchState state)
        {
            var scope = _mount.Q<Label>("combat-scope");
            scope.text = _text.Get("combat_scope");
            scope.style.display = DisplayStyle.None;
            CombatState combat = state.Combat;
            if (combat == null ||
                state.Phase is not (TurnPhase.CombatSubflow or TurnPhase.TurnPaused or TurnPhase.PostActionAndTradeGate) ||
                (state.Phase == TurnPhase.PostActionAndTradeGate && combat.Owner != state.ActivePlayer))
            {
                _battle.text = "";
                _notice.text = state.Notice;
                _notice.RemoveFromClassList("combat-notice-badstuff");
                _notice.style.backgroundImage = StyleKeyword.None;
                _combatArena.Clear();
                _combatArena.style.display = DisplayStyle.None;
                _diceAnim?.Pause();
                _diceAnim = null;
                if (_dicePanel != null)
                {
                    _dicePanel.Clear();
                    _dicePanel.style.display = DisplayStyle.None;
                }
                if (_monsterSpecialBadge != null)
                {
                    _monsterSpecialBadge.Clear();
                    _monsterSpecialBadge.style.display = DisplayStyle.None;
                }
                return;
            }

            string die = combat.Die == 0 ? "" : "   Zar " + combat.Die + " + " + combat.EscapeModifier + " / 5+";
            if (combat.Stage == CombatStage.EscapeWindow && combat.EscapingPlayer.HasValue)
                die = "   " + (state.Seats.FirstOrDefault(seat => seat.Id == combat.EscapingPlayer)?.Name ?? "Oyuncu") +
                    " → " + combat.EscapeMonsterTitle + " (" + (combat.EscapeIndex + 1) + "/" + combat.EscapeCount + ")" + die;
            string time = state.ReactionRemaining > 0 ? "   " + Math.Ceiling(state.ReactionRemaining / 1000d) + " sn" :
                state.EscapeRemaining > 0 ? "   " + Math.Ceiling(state.EscapeRemaining / 1000d) + " sn" : "";
            _battle.text = "Oyuncu " + combat.PlayerPower + "   /   Canavar " + combat.MonsterPower + die + time;
            _notice.text = (combat.Stage == CombatStage.VictoryWindow && state.ReactionRemaining > 0)
                ? string.Format(_text.Get("combat_reaction_countdown"), state.ReactionRemaining / 1000f)
                : combat.Notice.Length > 0 ? combat.Notice :
                (combat.CanWin ? "Zafer mümkün" : "Güç yetmiyor") + (combat.WinsTies ? " · Savaşçı eşitliği kazanır" : " · Eşitliği canavar kazanır") +
                "\nÖdül " + combat.Levels + " seviye · " + combat.Treasures + " hazine";
            _notice.tooltip = _text.Get("combat_scope");
            var badStuffTex = TableArt.CombatTexture("Frame_MonsterInfoBadStuff");
            if (badStuffTex != null)
            {
                _notice.style.backgroundImage = new StyleBackground(badStuffTex);
                _notice.AddToClassList("combat-notice-badstuff");
            }

            // Build visual combat arena with shields, monster level, and buff/debuff arrows
            _combatArena.Clear();
            _combatArena.style.display = DisplayStyle.Flex;
            _combatArena.EnableInClassList("combat-arena-win", combat.CanWin);
            _combatArena.EnableInClassList("combat-arena-lose", !combat.CanWin);

            ClientSeatState ownerSeat = state.Seats.FirstOrDefault(s => s.Id == combat.Owner);
            VisibleCard? monsterCard = state.View.Cards.FirstOrDefault(c => c.Id == combat.Monster);
            CardDefinition monsterDef = monsterCard.HasValue ? _definition(monsterCard.Value) : null;
            int ownerLevel = ownerSeat?.Level ?? combat.PlayerPower;
            int playerMod = combat.PlayerPower - ownerLevel;
            int baseMonsterLevel = monsterDef?.MonsterData?.MonsterLevel ?? combat.MonsterPower;
            int monsterMod = combat.MonsterPower - baseMonsterLevel;

            // Player side
            var playerSide = new VisualElement { pickingMode = PickingMode.Ignore };
            playerSide.AddToClassList("combat-side");
            if (ownerSeat != null)
            {
                var pAvatar = TableArt.Avatar(ownerSeat.Avatar);
                pAvatar.AddToClassList("combat-avatar");
                playerSide.Add(pAvatar);
            }
            if (combat.Helper.HasValue)
            {
                var helperSeat = state.Seats.FirstOrDefault(s => s.Id == combat.Helper.Value);
                if (helperSeat != null)
                {
                    var hAvatar = TableArt.Avatar(helperSeat.Avatar);
                    hAvatar.name = "combat-helper-avatar";
                    hAvatar.AddToClassList("combat-avatar");
                    playerSide.Add(hAvatar);
                }
            }
            var playerModCol = BuildModColumn("combat-player-mod", playerMod, "Sv." + ownerLevel);
            if (playerModCol != null) playerSide.Add(playerModCol);
            playerSide.Add(BuildShield("combat-player-power", combat.PlayerPower, combat.CanWin));
            _combatArena.Add(playerSide);

            var vs = new Label("VS") { pickingMode = PickingMode.Ignore };
            vs.AddToClassList("combat-vs");
            if (TableArt.TitleFont != null) vs.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            _combatArena.Add(vs);

            // Monster side
            var monsterSide = new VisualElement { pickingMode = PickingMode.Ignore };
            monsterSide.AddToClassList("combat-side");
            monsterSide.Add(BuildShield("combat-monster-power", combat.MonsterPower, !combat.CanWin));
            var monsterModCol = BuildModColumn("combat-monster-mod", monsterMod, null);
            if (monsterModCol != null) monsterSide.Add(monsterModCol);

            var meta = new VisualElement { pickingMode = PickingMode.Ignore };
            meta.AddToClassList("combat-monster-meta");
            var levelText = string.Format(_text.Get("monster_level_badge"), baseMonsterLevel);
            var levelPill = new Label(levelText) { name = "combat-monster-level", pickingMode = PickingMode.Ignore };
            levelPill.AddToClassList("combat-level-pill");
            if (TableArt.TitleFont != null) levelPill.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            meta.Add(levelPill);

            var rewards = new VisualElement { pickingMode = PickingMode.Ignore };
            rewards.AddToClassList("combat-rewards-row");
            rewards.Add(BuildRewardChip("Icon_LevelUp", combat.Levels));
            rewards.Add(BuildRewardChip("Icon_Treasures", combat.Treasures));
            meta.Add(rewards);
            monsterSide.Add(meta);
            _combatArena.Add(monsterSide);

            UpdateDicePanel(combat);
            UpdateMonsterSpecialBadge(state);
        }

        private bool HasActiveCrawlingHand(ClientMatchState state) =>
            state?.View.Cards.Any(c => c.Zone == CardZone.InCombat &&
                _definition(c)?.SpecialHandlerId == "crawling_hand_wishing_ring_transform") == true;

        private void UpdateMonsterSpecialBadge(ClientMatchState state)
        {
            if (_monsterSpecialBadge == null) return;
            _monsterSpecialBadge.Clear();
            CombatState combat = state?.Combat;
            if (combat == null || state.Phase != TurnPhase.CombatSubflow)
            {
                _monsterSpecialBadge.style.display = DisplayStyle.None;
                return;
            }

            bool isFighter = combat.Owner == state.View.Viewer || combat.Helper == state.View.Viewer;
            var activeMonsters = state.View.Cards
                .Where(c => c.Zone == CardZone.InCombat && _definition(c)?.Category == CardCategory.Monster)
                .ToArray();

            bool hasPitbull = activeMonsters.Any(m => _definition(m)?.SpecialHandlerId == "pitbull_discard_pole_for_auto_escape");
            if (hasPitbull && isFighter && combat.Stage is (CombatStage.Decision or CombatStage.EscapeWindow))
            {
                var poles = state.View.Cards
                    .Where(c => c.OwnerId == state.View.Viewer &&
                        c.Zone is (CardZone.Equipped or CardZone.InBackpack or CardZone.InHand) &&
                        CardDefinition.IsPitbullPoleOrStaff(c.CardId))
                    .ToArray();
                if (poles.Length > 0)
                {
                    var btn = new Button(() =>
                    {
                        if (poles.Length == 1)
                        {
                            GameAudio.Play(SoundEffect.EscapeDice);
                            _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, poles[0].Id,
                                value: (int)ClassAbilityKind.MonsterSpecialAction));
                        }
                        else
                        {
                            OpenPitbullEscapeModal(poles);
                        }
                    }) { name = "badge-pitbull-escape", text = _text.Get("p23g_pitbull_escape_btn") };
                    _monsterSpecialBadge.Add(btn);
                }
            }

            bool hasCrawlingHand = activeMonsters.Any(m => _definition(m)?.SpecialHandlerId == "crawling_hand_wishing_ring_transform");
            if (hasCrawlingHand && combat.Stage is (CombatStage.Decision or CombatStage.VictoryWindow))
            {
                VisibleCard ring = state.View.Cards.FirstOrDefault(c =>
                    c.OwnerId == state.View.Viewer && c.Zone == CardZone.InHand &&
                    _definition(c)?.SpecialHandlerId == "cancel_any_curse");
                if (ring.Id.Value != 0)
                {
                    var btn = new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.CardPlay);
                        SendCombatCard(ring.Id, 0);
                    }) { name = "badge-crawling-hand-ring", text = _text.Get("p23g_crawling_hand_btn") };
                    _monsterSpecialBadge.Add(btn);
                }
            }

            _monsterSpecialBadge.style.display = _monsterSpecialBadge.childCount > 0
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }

        private void UpdateDicePanel(CombatState combat)
        {
            if (_dicePanel == null) return;
            _dicePanel.Clear();
            if (combat == null || combat.Die <= 0)
            {
                _diceAnim?.Pause();
                _diceAnim = null;
                _dicePanel.style.display = DisplayStyle.None;
                return;
            }

            var finalFace = TableArt.DiceTexture(combat.Die);
            var icon = new Image
            {
                name = "dice-icon",
                image = finalFace,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            icon.AddToClassList("dice-icon");
            _dicePanel.Add(icon);

            int total = combat.Die + combat.EscapeModifier;
            bool escaped = combat.EscapeRollSucceeded;
            string modStr = combat.EscapeModifier > 0
                ? $" + {combat.EscapeModifier}"
                : combat.EscapeModifier < 0
                    ? $" - {-combat.EscapeModifier}"
                    : string.Empty;
            var result = new Label(string.Format(
                _text.Get(escaped ? "dice_roll_success" : "dice_roll_fail"),
                combat.Die, modStr, total))
            {
                name = "dice-result",
                pickingMode = PickingMode.Ignore
            };
            if (escaped && total < 5) result.text += " · Takip etmeme / otomatik ka\u00e7\u0131\u015f";
            else if (!escaped && total >= 5) result.text += " · Normal zarla ka\u00e7\u0131lamaz";
            result.AddToClassList("dice-result");
            result.AddToClassList(escaped ? "dice-result-win" : "dice-result-fail");
            _dicePanel.Add(result);
            _dicePanel.style.display = DisplayStyle.Flex;

            string rollKey = $"{combat.EncounterId}:{combat.EscapeIndex}:{combat.EscapingPlayer}:{combat.Die}:{combat.Stage}";
            if (combat.Stage == CombatStage.EscapeWindow && _lastAnimatedDiceKey != rollKey)
            {
                _lastAnimatedDiceKey = rollKey;
                GameAudio.Play(SoundEffect.EscapeDice);
                _diceAnim?.Pause();
                _diceAnim = null;
                if (!Application.isBatchMode)
                {
                    int step = 0;
                    const int maxSteps = 6;
                    long intervalMs = GameSettings.FastAnimations ? 25 : 70;
                    _diceAnim = _dicePanel.schedule.Execute(() =>
                    {
                        step++;
                        if (step >= maxSteps)
                        {
                            icon.image = finalFace;
                            _diceAnim?.Pause();
                            _diceAnim = null;
                            return;
                        }
                        icon.image = (step & 1) == 0
                            ? TableArt.DiceSpinTexture(step)
                            : TableArt.DiceTexture(((combat.Die + step) % 6) + 1);
                    }).Every(intervalMs);
                }
            }
        }

        private static VisualElement BuildShield(string labelName, int power, bool glow)
        {
            var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
            wrap.AddToClassList("combat-shield-wrap");
            if (glow)
            {
                var glowTex = TableArt.CombatTexture("StrengthGlow");
                if (glowTex != null)
                {
                    var glowEl = new VisualElement { pickingMode = PickingMode.Ignore };
                    glowEl.AddToClassList("combat-glow");
                    glowEl.style.backgroundImage = new StyleBackground(glowTex);
                    wrap.Add(glowEl);
                }
            }
            var shield = new VisualElement { pickingMode = PickingMode.Ignore };
            shield.AddToClassList("combat-shield");
            var shieldTex = TableArt.CombatTexture("Icon_Strength");
            if (shieldTex != null) shield.style.backgroundImage = new StyleBackground(shieldTex);
            var num = new Label(power.ToString()) { name = labelName, pickingMode = PickingMode.Ignore };
            num.AddToClassList("combat-power-num");
            if (TableArt.TitleFont != null) num.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            shield.Add(num);
            wrap.Add(shield);
            return wrap;
        }

        private VisualElement BuildModColumn(string modName, int delta, string breakdown)
        {
            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.AddToClassList("combat-mod-col");
            if (delta != 0)
            {
                string arrowKey = delta > 0 ? "Icon_StatBuffArrow" : "Icon_StatDebuffArrow";
                var arrowTex = TableArt.CombatTexture(arrowKey);
                if (arrowTex != null)
                {
                    var arrow = new VisualElement { pickingMode = PickingMode.Ignore };
                    arrow.AddToClassList("combat-arrow");
                    arrow.style.backgroundImage = new StyleBackground(arrowTex);
                    col.Add(arrow);
                }
                string modStr = delta > 0
                    ? string.Format(_text.Get("combat_buff_fmt"), delta)
                    : string.Format(_text.Get("combat_debuff_fmt"), delta);
                var badge = new Label(modStr) { name = modName, pickingMode = PickingMode.Ignore };
                badge.AddToClassList("combat-mod-badge");
                badge.AddToClassList(delta > 0 ? "combat-mod-buff" : "combat-mod-debuff");
                col.Add(badge);
            }
            else
            {
                var badge = new Label("0") { name = modName, pickingMode = PickingMode.Ignore };
                badge.AddToClassList("combat-mod-badge");
                badge.style.opacity = 0.6f;
                col.Add(badge);
            }
            if (!string.IsNullOrEmpty(breakdown))
            {
                var bd = new Label(breakdown) { pickingMode = PickingMode.Ignore };
                bd.AddToClassList("combat-breakdown");
                col.Add(bd);
            }
            return col;
        }

        private static VisualElement BuildRewardChip(string iconName, int amount)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("combat-reward-chip");
            var tex = TableArt.CardIcon(iconName);
            if (tex != null)
            {
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("combat-reward-icon");
                icon.style.backgroundImage = new StyleBackground(tex);
                chip.Add(icon);
            }
            var val = new Label(amount.ToString()) { pickingMode = PickingMode.Ignore };
            val.AddToClassList("combat-reward-val");
            chip.Add(val);
            return chip;
        }

        private void SeatRack(ClientSeatState seat, int offset, int count, int handSize, int doorCount, int treasureCount, bool active)
        {
            double angle = 2 * Math.PI * offset / count;
            float x = offset == 0 ? 13.75f : (float)(50 - 38 * Math.Sin(angle));
            float y = offset == 0 ? 104f : (float)(44 + 33 * Math.Cos(angle));
            var pod = new VisualElement { name = "seat-" + seat.Id.Value };
            pod.AddToClassList("seat");
            pod.EnableInClassList("active-seat", active);
            pod.EnableInClassList("viewer-seat", offset == 0);
            pod.style.left = Length.Percent(x);
            pod.style.top = Length.Percent(y);
            if (active)
            {
                _stone.style.left = Length.Percent(x);
                _stone.style.top = Length.Percent(y);
            }
            var head = new VisualElement();
            head.AddToClassList("seat-head");
            var portraitWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            portraitWrap.AddToClassList("seat-portrait-wrap");
            if (active)
            {
                var glowTex = TableArt.CombatTexture("Glow_Yellow");
                if (glowTex != null)
                {
                    var glow = new VisualElement { pickingMode = PickingMode.Ignore };
                    glow.AddToClassList("seat-portrait-glow");
                    glow.style.backgroundImage = new StyleBackground(glowTex);
                    portraitWrap.Add(glow);
                }
                var banner = new Label(offset == 0 ? "★ SIRA SENDE" : "★ SIRA ONDA") { pickingMode = PickingMode.Ignore };
                banner.AddToClassList("active-turn-banner");
                if (TableArt.TitleFont != null) banner.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                pod.Add(banner);
            }
            var portrait = TableArt.Avatar(seat.Avatar);
            portrait.AddToClassList("portrait");
            portrait.EnableInClassList("active-portrait", active);
            portraitWrap.Add(portrait);
            head.Add(portraitWrap);
            var identity = new VisualElement();
            var seatNameLbl = new Label(seat.Name) { enableRichText = false, name = "name-" + seat.Id.Value };
            if (TableArt.TitleFont != null) seatNameLbl.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            identity.style.flexShrink = 1;
            identity.style.minWidth = 0;
            var nameRow = new VisualElement();
            nameRow.AddToClassList("seat-name-row");
            seatNameLbl.style.flexShrink = 1;
            seatNameLbl.style.overflow = Overflow.Hidden;
            nameRow.Add(seatNameLbl);
            var gender = new Label(seat.Gender == 1 ? "♀ Kadın" : seat.Gender == 2 ? "♂ Erkek" : "—")
            { name = "gender-" + seat.Id.Value, tooltip = "Güncel karakter cinsiyeti" };
            gender.AddToClassList("gender-badge");
            nameRow.Add(gender);
            identity.Add(nameRow);
            var stats = new Label(string.Format(_text.Get("seat_stats"), seat.Level, seat.GearBonus));
            if (_state?.Phase == TurnPhase.CharacterPreparation)
            {
                stats.name = "preparation-seat-" + seat.Id.Value;
                stats.text += " · " + _text.Get(seat.Ready ? "preparation_seat_ready" : "preparation_seat_building");
                stats.style.color = seat.Ready ? new Color(0.55f, 1f, 0.55f) : new Color(1f, 0.85f, 0.45f);
            }
            identity.Add(stats);
            head.Add(identity);
            var sText = (seat.Level + seat.GearBonus).ToString();
            var strengthTex = TableArt.CombatTexture("Icon_Strength");
            if (strengthTex != null)
            {
                var badge = new VisualElement { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("seat-strength-badge");
                var badgeImg = new Image { image = strengthTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                badgeImg.style.position = Position.Absolute;
                badgeImg.style.left = 0; badgeImg.style.right = 0; badgeImg.style.top = 0; badgeImg.style.bottom = 0;
                badge.Add(badgeImg);
                var sVal = new Label(sText) { pickingMode = PickingMode.Ignore };
                sVal.AddToClassList("seat-strength-val");
                if (TableArt.TitleFont != null) sVal.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                badge.Add(sVal);
                head.Add(badge);
            }
            var hidden = new VisualElement();
            hidden.AddToClassList("hidden-hand");
            if (doorCount + treasureCount > 0 || handSize == 0)
            {
                var splitRow = new VisualElement { pickingMode = PickingMode.Ignore };
                splitRow.AddToClassList("hand-split-row");
                var doorChip = new VisualElement { tooltip = $"{doorCount} Kapı kartı" };
                doorChip.AddToClassList("hand-split-chip");
                var doorIcon = new Image { image = TableArt.CardBackTexture(CardDeckType.Door), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                doorIcon.AddToClassList("hand-split-icon");
                doorChip.Add(doorIcon);
                var doorLbl = new Label(doorCount.ToString()) { pickingMode = PickingMode.Ignore };
                doorLbl.AddToClassList("hand-split-val");
                doorChip.Add(doorLbl);
                splitRow.Add(doorChip);

                var trChip = new VisualElement { tooltip = $"{treasureCount} Hazine kartı" };
                trChip.AddToClassList("hand-split-chip");
                var trIcon = new Image { image = TableArt.CardBackTexture(CardDeckType.Treasure), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                trIcon.AddToClassList("hand-split-icon");
                trChip.Add(trIcon);
                var trLbl = new Label(treasureCount.ToString()) { pickingMode = PickingMode.Ignore };
                trLbl.AddToClassList("hand-split-val");
                trChip.Add(trLbl);
                splitRow.Add(trChip);
                hidden.Add(splitRow);
            }
            else
            {
                hidden.Add(new Label(handSize + " kart"));
            }
            if (active) hidden.Add(new Label(offset == 0 ? "● Sıra sende" : "● Sıra onda"));
            head.Add(hidden);
            pod.Add(head);
            if (seat.ActiveCurses != ActiveCurseFlags.None)
            {
                var curseStrip = new VisualElement { name = "seat-curses-" + seat.Id.Value };
                curseStrip.AddToClassList("seat-curses-strip");
                foreach (var entry in CurseBadgeDescriptors)
                {
                    if ((seat.ActiveCurses & entry.Flag) == 0) continue;
                    string label = _text.Get(entry.LabelKey);
                    string desc = _text.Get(entry.DescKey);
                    var chip = new Button(() => OpenCurseDetailModal(seat.Name, label, desc))
                    {
                        name = "curse-badge-" + seat.Id.Value + "-" + entry.Id,
                        text = label,
                        tooltip = desc
                    };
                    chip.AddToClassList("seat-curse-chip");
                    curseStrip.Add(chip);
                }
                pod.Add(curseStrip);
            }
            var rack = new VisualElement { name = "rack-" + seat.Id.Value };
            rack.AddToClassList("rack");
            foreach (string section in new[] { "identity", "gear", "bag" })
            {
                var group = new VisualElement();
                group.AddToClassList("inventory-group");
                var items = _state.View.Cards.Where(card => card.OwnerId == seat.Id &&
                    (section == "bag" ? card.Zone == CardZone.InBackpack : card.Zone == CardZone.Equipped &&
                        (section == "identity" ? IsIdentity(_definition(card)) :
                            !IsIdentity(_definition(card))))).ToArray();
                string title = section == "identity" ? "Kimlik" : section == "gear" ? "Kuşanılmış" : "Çanta";
                var expand = new Button(() => InspectInventory(seat.Name + " · " + title, items))
                    { name = "inventory-" + section + "-" + seat.Id.Value, text = title + " · " + items.Length };
                expand.tooltip = "Bütün açık kartları göster";
                group.Add(expand);
                var cards = new ScrollView(ScrollViewMode.Horizontal) { name = section + "-" + seat.Id.Value };
                cards.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                cards.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                cards.AddToClassList("inventory-cards");
                cards.tooltip = "Kartı seçerek tam açıklamayı aç";
                group.Add(cards);
                int maxVisible = offset == 0 ? 2 : 1;
                if (items.Length > maxVisible)
                {
                    var more = new Button(() => InspectInventory(seat.Name + " · " + title, items))
                    {
                        name = "inventory-more-" + section + "-" + seat.Id.Value,
                        text = "+" + (items.Length - maxVisible),
                        tooltip = "Tümünü göster"
                    };
                    more.AddToClassList("inventory-more-badge");
                    if (TableArt.TitleFont != null) more.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                    group.Add(more);
                }
                rack.Add(group);
            }
            pod.Add(rack);
            _seats.Add(pod);
        }

        private VisualElement BuildCombatBonusColumn(string name, string headerText, VisibleCard[] cards, bool isPlayer)
        {
            var col = new VisualElement { name = name };
            col.AddToClassList("combat-bonus-col");
            col.AddToClassList(isPlayer ? "combat-player-bonuses" : "combat-monster-bonuses");
            var header = new Label($"{headerText} ({cards.Length})") { enableRichText = false, pickingMode = PickingMode.Ignore };
            header.AddToClassList("combat-bonus-header");
            if (TableArt.TitleFont != null) header.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            col.Add(header);
            var stack = new VisualElement();
            stack.AddToClassList("combat-bonus-stack");
            for (int i = 0; i < cards.Length; i++)
            {
                var cardRow = CardRow(stack, cards[i]);
                cardRow.AddToClassList("combat-bonus-card");
                if (i > 0) cardRow.AddToClassList("combat-bonus-card-stacked");
            }
            col.Add(stack);
            return col;
        }

        private VisualElement InventoryTile(VisualElement parent, VisibleCard card)
        {
            var row = new VisualElement { name = "card-" + card.Id.Value };
            row.AddToClassList("table-card");
            row.AddToClassList("small-card");
            row.AddToClassList("square-tile");

            CardDefinition definition = _definition(card);
            bool isIdentity = IsIdentity(definition);
            row.EnableInClassList("restricted-equipment", UsageRestrictionsText(definition).Length > 0);

            var face = new Button(() => Inspect(card)) { name = "inspect-" + card.Id.Value };
            face.AddToClassList("tile-face");
            if (isIdentity) face.AddToClassList("tile-identity");
            var frameTex = TableArt.SquareThumbFrame(definition);
            if (frameTex != null) face.style.backgroundImage = new StyleBackground(frameTex);
            var attachedChildren = _state?.View?.Cards?.Where(c => c.AttachedToCardId == card.Id).ToArray()
                ?? Array.Empty<VisibleCard>();
            string linkTooltip = string.Empty;
            if (card.AttachedToCardId.HasValue)
            {
                VisibleCard? host = _state?.View?.Cards?.FirstOrDefault(c => c.Id == card.AttachedToCardId.Value);
                if (host.HasValue && host.Value.Id.Value != 0)
                    linkTooltip += "\nBağlı olduğu eşya: " + (_definition(host.Value)?.TitleTr ?? host.Value.CardId);
            }
            if (attachedChildren.Length > 0)
            {
                linkTooltip += "\nBağlı kartlar: " + string.Join(", ",
                    attachedChildren.Select(c => _definition(c)?.TitleTr ?? c.CardId));
            }
            face.tooltip = (definition?.TitleTr ?? card.CardId) + "\n" + definition?.DescriptionTr + "\n" +
                UsageRestrictionsText(definition) + linkTooltip;

            var artBox = new VisualElement { pickingMode = PickingMode.Ignore };
            artBox.AddToClassList("tile-art-box");
            artBox.Add(TableArt.Card(definition?.ArtAssetId, 6 + (int)(definition?.Category ?? CardCategory.Special)));
            face.Add(artBox);

            string titleText = definition?.TitleTr ?? card.CardId;
            var title = new Label(titleText) { enableRichText = false, name = "title-" + card.Id.Value, pickingMode = PickingMode.Ignore };
            title.AddToClassList("tile-title");
            face.Add(title);

            if (card.Cursed)
            {
                var badge = new Label("Zamazingo") { pickingMode = PickingMode.Ignore, tooltip = "Lanetli Zamazingo bu eşyaya bağlı: bonus 0, gönüllü çıkarılamaz." };
                badge.AddToClassList("tile-curse-badge");
                face.Add(badge);
            }
            else if (definition?.Category == CardCategory.Equipment && definition.Bonus != null && definition.Bonus.BaseBonus != 0)
            {
                var bonus = new Label("+" + definition.Bonus.BaseBonus) { pickingMode = PickingMode.Ignore };
                bonus.AddToClassList("tile-bonus");
                face.Add(bonus);
            }

            if (attachedChildren.Length > 0 || card.AttachedToCardId.HasValue || card.Cheated || card.HirelingCarried)
            {
                string linkBadge = card.Cheated ? "Hile" :
                    card.HirelingCarried ? "Hamal" :
                    attachedChildren.Length > 0 ? "+" + attachedChildren.Length + " Bağlı" :
                    "Bağlı";
                var mark = new Label(linkBadge) { pickingMode = PickingMode.Ignore };
                mark.AddToClassList("tile-link-badge");
                face.Add(mark);
            }

            // Full card preview on hover/focus (same 300x508 preview as hand cards)
            face.RegisterCallback<PointerEnterEvent>(_ => ShowHover(card));
            face.RegisterCallback<PointerLeaveEvent>(_ => _hover.style.display = DisplayStyle.None);
            face.RegisterCallback<FocusInEvent>(_ => ShowHover(card));
            face.RegisterCallback<FocusOutEvent>(_ => _hover.style.display = DisplayStyle.None);

            row.Add(face);
            parent.Add(row);
            return row;
        }

        private VisualElement CardRow(VisualElement parent, VisibleCard card, bool isFan = false)
        {
            var row = new VisualElement { name = "card-" + card.Id.Value };
            row.AddToClassList("table-card");
            VisualElement cardHost = row;
            if (isFan)
            {
                cardHost = new VisualElement();
                cardHost.AddToClassList("fan-card-visual");
                row.Add(cardHost);
            }
            CardDefinition definition = _definition(card);
            var face = new Button(() => Inspect(card)) { name = "inspect-" + card.Id.Value };
            face.AddToClassList("card-face");
            var frameTex = TableArt.CardFrame(definition);
            if (frameTex != null) face.style.backgroundImage = new StyleBackground(frameTex);
            face.tooltip = (definition?.TitleTr ?? card.CardId) + "\n" + definition?.DescriptionTr + "\n" + UsageRestrictionsText(definition);

            var highlightTex = TableArt.CardSelectionHighlight;
            if (highlightTex != null)
            {
                var highlight = new VisualElement { pickingMode = PickingMode.Ignore };
                highlight.AddToClassList("card-highlight");
                highlight.style.backgroundImage = new StyleBackground(highlightTex);
                cardHost.Add(highlight);
            }

            PopulatePhysicalCard(face, definition, card.CardId, isFan ? FitTitleFont((definition?.TitleTr ?? card.CardId).Length) : 10f,
                isFan ? FitDescFont((definition?.DescriptionTr ?? "").Length) : 8.5f, 9.5f);

            // Only attach hover listeners to face for non-fan cards; fan cards manage hover on row
            // so moving between the card face and its action buttons never flickers or closes the preview.
            if (!isFan)
            {
                face.RegisterCallback<PointerEnterEvent>(_ => ShowHover(card));
                face.RegisterCallback<PointerLeaveEvent>(_ => _hover.style.display = DisplayStyle.None);
                face.RegisterCallback<FocusInEvent>(_ => ShowHover(card));
                face.RegisterCallback<FocusOutEvent>(_ => _hover.style.display = DisplayStyle.None);
            }
            cardHost.Add(face);
            if (card.Cursed || card.Cheated || card.HirelingCarried)
            {
                var badge = new Label(card.Cursed ? "Lanetli" : card.Cheated ? "Hile" : "Hamal");
                badge.AddToClassList("card-badge");
                cardHost.Add(badge);
            }
            parent.Add(row);
            return row;
        }

        private static VisualElement BuildCardStats(CardDefinition def)
        {
            if (def == null) return null;
            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.AddToClassList("card-stats");
            if (def.Category == CardCategory.Monster && def.MonsterData != null)
            {
                AddStatBox(col, "icon_LevelCard", def.MonsterData.MonsterLevel.ToString());
                if (def.MonsterData.TreasuresReward > 0)
                    AddStatChip(col, "Icon_Treasures", def.MonsterData.TreasuresReward.ToString());
                if (def.MonsterData.LevelsReward > 0)
                    AddStatChip(col, "Icon_LevelUp", def.MonsterData.LevelsReward.ToString());
            }
            else if (def.Category == CardCategory.Equipment)
            {
                if (def.Bonus != null && def.Bonus.BaseBonus != 0)
                    AddStatBox(col, "Icon_Strength_Small", "+" + def.Bonus.BaseBonus);
                string slotIcon = SlotIconName(def.Slot, def.HandSlotDelta);
                if (slotIcon != null) AddStatChip(col, slotIcon, null);
                if (def.GoldValue.HasValue && def.GoldValue.Value > 0)
                    AddStatChip(col, "Icon_Gold", def.GoldValue.Value.ToString());
            }
            else if (def.GoldValue.HasValue && def.GoldValue.Value > 0)
            {
                AddStatChip(col, "Icon_Gold", def.GoldValue.Value.ToString());
            }
            return col.childCount > 0 ? col : null;
        }

        private static void AddStatBox(VisualElement parent, string iconName, string value)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList("stat-icon-box");
            var tex = TableArt.CardIcon(iconName);
            if (tex != null) box.style.backgroundImage = new StyleBackground(tex);
            if (!string.IsNullOrEmpty(value))
            {
                var label = new Label(value) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("stat-icon-box-val");
                box.Add(label);
            }
            parent.Add(box);
        }

        private static void AddStatChip(VisualElement parent, string iconName, string value)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("stat-chip");
            var tex = TableArt.CardIcon(iconName);
            if (tex != null)
            {
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("stat-icon");
                icon.style.backgroundImage = new StyleBackground(tex);
                chip.Add(icon);
            }
            if (!string.IsNullOrEmpty(value))
            {
                var label = new Label(value) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("stat-val");
                chip.Add(label);
            }
            parent.Add(chip);
        }

        private static string SlotIconName(CardSlot slot, int handSlotDelta) => slot switch
        {
            CardSlot.Head => "Icon_Helmet",
            CardSlot.Armor => "Icon_Armor",
            CardSlot.Footwear => "Icon_Foot",
            CardSlot.Hand1 => "icon_Hand",
            CardSlot.Hand2 => "Icon_TwoHandedItem",
            _ => null
        };

        private static float FitTitleFont(int len) => len <= 12 ? 12f : len <= 22 ? 10.5f : 9f;
        private static float FitDescFont(int len) => len <= 42 ? 10f : len <= 85 ? 8.5f : len <= 140 ? 7.5f : 6.8f;
        private static float FitHoverDescFont(int len) => len <= 80 ? 14.5f : len <= 150 ? 12.5f : 11f;

        private void Raise(VisualElement row, VisibleCard card, float angle, bool raised)
        {
            row.EnableInClassList("raised", raised);
            var fanVisual = row.Q(className: "fan-card-visual") ?? row;
            fanVisual.style.rotate = new Rotate(Angle.Degrees(raised ? 0 : angle));
            if (raised) { row.BringToFront(); ShowHover(card); }
            else
            {
                _hover.style.display = DisplayStyle.None;
                if (row.parent == _hand)
                    _hand.Sort((first, second) => ((int)first.userData).CompareTo((int)second.userData));
            }
        }

        private void ShowHover(VisibleCard card)
        {
            if (!GameSettings.ShowHoverPreview) { _hover.style.display = DisplayStyle.None; return; }
            GameAudio.Play(SoundEffect.CardHover);
            _hover.Clear();
            CardDefinition definition = _definition(card);
            var frameTex = TableArt.CardFrame(definition);
            if (frameTex != null) _hover.style.backgroundImage = new StyleBackground(frameTex);

            _hover.style.paddingLeft = 18;
            _hover.style.paddingRight = 18;
            _hover.style.paddingTop = 18;
            _hover.style.paddingBottom = 16;
            _hover.style.flexDirection = FlexDirection.Column;
            _hover.style.justifyContent = Justify.SpaceBetween;
            _hover.style.alignItems = Align.Center;
            PopulatePhysicalCard(_hover, definition, card.CardId, 18f, FitHoverDescFont((definition?.DescriptionTr ?? "").Length), 13f);
            var caption = new Label(CardCaption(card)) { enableRichText = false, pickingMode = PickingMode.Ignore };
            caption.AddToClassList("hover-caption");
            _hover.Add(caption);

            _hover.style.display = DisplayStyle.Flex;
        }

        private static void PopulatePhysicalCard(VisualElement host, CardDefinition def, string fallbackId,
            float titleSize, float descSize, float metaSize)
        {
            // Header block (matches physical Turkish Munchkin cards)
            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.style.width = new Length(100, LengthUnit.Percent);
            header.style.alignItems = Align.Center;
            header.style.flexShrink = 0;

            if (def?.Category == CardCategory.Monster && def.MonsterData != null)
            {
                var kicker = new Label("SEVİYE " + def.MonsterData.MonsterLevel) { pickingMode = PickingMode.Ignore };
                kicker.AddToClassList("card-kicker");
                kicker.style.fontSize = metaSize;
                if (TableArt.TitleFont != null) kicker.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                header.Add(kicker);
                if (def.Tags.IsUndead)
                {
                    var sub = new Label("Yaşayan Ölü") { pickingMode = PickingMode.Ignore };
                    sub.AddToClassList("card-subkicker");
                    sub.style.fontSize = Math.Max(8f, metaSize - 2f);
                    header.Add(sub);
                }
            }
            else if (def != null && def.Bonus != null && def.Bonus.BaseBonus > 0)
            {
                var kicker = new Label("+" + def.Bonus.BaseBonus + " BONUS") { pickingMode = PickingMode.Ignore };
                kicker.AddToClassList("card-kicker");
                kicker.style.fontSize = metaSize;
                if (TableArt.TitleFont != null) kicker.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                header.Add(kicker);
            }

            string titleText = (def?.TitleTr ?? fallbackId).ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            var title = new Label(titleText) { enableRichText = false, pickingMode = PickingMode.Ignore };
            title.AddToClassList("card-title");
            title.style.fontSize = titleSize;
            if (TableArt.TitleFont != null) title.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            header.Add(title);
            host.Add(header);

            // Center authentic artwork (transparent PNG, no white box; first <Image> in #detail)
            var artWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            artWrap.AddToClassList("card-art-wrap");
            artWrap.Add(TableArt.Card(def?.ArtAssetId, 6 + (int)(def?.Category ?? CardCategory.Special)));
            host.Add(artWrap);

            // Description block
            string descText = def?.Category == CardCategory.GoUpLevel && string.IsNullOrEmpty(def.SpecialHandlerId)
                ? "BİR SEVİYE ATLAYIN"
                : (def?.DescriptionTr ?? "");
            var desc = new Label(descText) { enableRichText = false, pickingMode = PickingMode.Ignore };
            desc.AddToClassList("card-description");
            desc.style.fontSize = descSize;
            desc.style.flexShrink = 0;
            host.Add(desc);
            string conditions = UsageRestrictionsText(def);
            if (conditions.Length > 0)
            {
                var use = new Label(conditions) { enableRichText = false, pickingMode = PickingMode.Ignore };
                use.AddToClassList("card-restrictions");
                use.style.fontSize = Math.Max(8f, Math.Min(14f, descSize));
                use.style.flexShrink = 0;
                host.Add(use);
            }

            // Footer strip (left: slot/levels, right: gold/treasures)
            string leftText = string.Empty;
            string rightText = string.Empty;
            if (def?.Category == CardCategory.Monster && def.MonsterData != null)
            {
                if (def.MonsterData.LevelsReward > 1)
                    leftText = def.MonsterData.LevelsReward + " Seviye";
                rightText = def.MonsterData.TreasuresReward + " Hazine";
            }
            else if (def?.Category == CardCategory.Equipment)
            {
                leftText = SlotLabelTr(def.Slot, def.HandSlotDelta, def.IsBig);
                rightText = (def.GoldValue ?? 0) > 0 ? def.GoldValue.Value + " Altın" : "Değersiz";
            }
            else if (def != null && (def.GoldValue ?? 0) > 0)
            {
                rightText = def.GoldValue.Value + " Altın";
            }
            else if (def?.Category == CardCategory.Class)
            {
                leftText = "Sınıf";
            }
            else if (def?.Category == CardCategory.Race)
            {
                leftText = "Irk";
            }

            if (leftText.Length > 0 || rightText.Length > 0)
            {
                var footer = new VisualElement { pickingMode = PickingMode.Ignore };
                footer.AddToClassList("card-footer");
                var leftLbl = new Label(leftText) { pickingMode = PickingMode.Ignore };
                leftLbl.AddToClassList("card-footer-left");
                leftLbl.style.fontSize = metaSize;
                var rightLbl = new Label(rightText) { pickingMode = PickingMode.Ignore };
                rightLbl.AddToClassList("card-footer-right");
                rightLbl.style.fontSize = metaSize;
                footer.Add(leftLbl);
                footer.Add(rightLbl);
                host.Add(footer);
            }
        }

        private static string UsageRestrictionsText(CardDefinition def)
        {
            if (def?.Category != CardCategory.Equipment || def.Restrictions == null) return string.Empty;
            var rules = new List<string>();
            var restrictions = def.Restrictions;
            if (restrictions.AllowedRaces.Count > 0)
                rules.Add("Yalnız ırk: " + string.Join(", ", restrictions.AllowedRaces.Select(IdentityLabelTr)));
            if (restrictions.AllowedClasses.Count > 0)
                rules.Add("Yalnız sınıf: " + string.Join(", ", restrictions.AllowedClasses.Select(IdentityLabelTr)));
            if (restrictions.ForbiddenRaces.Count > 0)
                rules.Add("Kullanamaz: " + string.Join(", ", restrictions.ForbiddenRaces.Select(IdentityLabelTr)));
            if (restrictions.ForbiddenClasses.Count > 0)
                rules.Add("Kullanamaz: " + string.Join(", ", restrictions.ForbiddenClasses.Select(IdentityLabelTr)));
            if (!string.IsNullOrEmpty(restrictions.RequiredGender))
                rules.Add("Yalnız " + IdentityLabelTr(restrictions.RequiredGender));
            return string.Join(" · ", rules);
        }

        private static string IdentityLabelTr(string key) => key switch
        {
            "warrior" => "Savaşçı", "cleric" => "Keşiş", "wizard" => "Büyücü", "thief" => "Hırsız",
            "dwarf" => "Cüce", "elf" => "Elf", "halfling" => "Buçukluk", "orc" => "Ork",
            "human" => "İnsan", "female" => "Kadın", "male" => "Erkek", _ => key
        };

        private static string SlotLabelTr(CardSlot slot, int handSlotDelta, bool isBig)
        {
            string baseSlot = slot switch
            {
                CardSlot.Head => "Miğfer",
                CardSlot.Armor => "Zırh",
                CardSlot.Footwear => "Ayakkabı",
                CardSlot.Hand1 => "Tek El",
                CardSlot.Hand2 => "Çift El",
                _ => ""
            };
            if (!isBig) return baseSlot;
            return baseSlot.Length > 0 ? baseSlot + " · Büyük" : "Büyük";
        }

        private bool HasUndeadCombatMonster(ClientMatchState state) =>
            state?.View?.Cards != null && state.View.Cards.Any(c => c.Zone == CardZone.InCombat &&
                (_definition(c) is CardDefinition d && (d.CardId == "db_undead" ||
                 (d.Category == CardCategory.Monster && d.Tags.IsUndead))));

        private static bool IsIdentity(CardDefinition definition) => definition != null &&
            (definition.Category is CardCategory.Class or CardCategory.Race ||
             definition.SpecialHandlerId is "half_breed" or "super_munchkin");

        private static bool IsSupportedCurseDef(CardDefinition def) =>
            def != null && def.Category == CardCategory.Curse;

        private void AddMandatoryChoiceButtons(ClientMatchState state)
        {
            var equipped = state.View.Cards.Where(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped).ToArray();
            var races = equipped.Where(c => _definition(c)?.Category == CardCategory.Race).ToArray();
            bool hasHalfBreed = equipped.Any(c => _definition(c)?.SpecialHandlerId == "half_breed");
            if (races.Length > 1 && !hasHalfBreed)
            {
                foreach (VisibleCard r in races)
                {
                    var rid = r.Id;
                    _actions.Add(new Button(() => Send(MatchCommandKind.SelectIdentity, rid))
                    {
                        name = "keep-race-" + rid.Value,
                        text = string.Format(_text.Get("table_keep_choice"), _definition(r)?.TitleTr ?? r.CardId)
                    });
                }
            }
            var classes = equipped.Where(c => _definition(c)?.Category == CardCategory.Class).ToArray();
            bool hasSuper = equipped.Any(c => _definition(c)?.SpecialHandlerId == "super_munchkin");
            if (classes.Length > 1 && !hasSuper)
            {
                foreach (VisibleCard cls in classes)
                {
                    var cid = cls.Id;
                    _actions.Add(new Button(() => Send(MatchCommandKind.SelectIdentity, cid))
                    {
                        name = "keep-class-" + cid.Value,
                        text = string.Format(_text.Get("table_keep_choice"), _definition(cls)?.TitleTr ?? cls.CardId)
                    });
                }
            }
            bool isDwarf = races.Any(c => _definition(c)?.SpecialHandlerId == "race_dwarf");
            var bigs = equipped.Where(c => _definition(c)?.Category == CardCategory.Equipment && _definition(c).IsBig).ToArray();
            if (!isDwarf && bigs.Length > 1)
            {
                foreach (VisibleCard b in bigs)
                {
                    var bid = b.Id;
                    _actions.Add(new Button(() => Send(MatchCommandKind.SelectBigItem, bid))
                    {
                        name = "keep-big-" + bid.Value,
                        text = string.Format(_text.Get("table_keep_choice"), _definition(b)?.TitleTr ?? b.CardId)
                    });
                }
            }

            var activeForCapacity = equipped.Where(c => !c.Cursed && !c.Cheated && !c.HirelingCarried).ToArray();
            var activeForHands = equipped.Where(c => !c.Cheated && !c.HirelingCarried).ToArray();
            int handCapacity = Math.Max(0, 2 + activeForCapacity.Sum(c => _definition(c)?.HandSlotDelta ?? 0));
            var handItems = activeForHands
                .Where(c => _definition(c)?.Slot is (CardSlot.Hand1 or CardSlot.Hand2))
                .ToArray();
            int usedHands = handItems.Sum(c => _definition(c).Slot == CardSlot.Hand2 ? 2 : 1);
            if (usedHands > handCapacity && handItems.Length > 0)
            {
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.UiClick);
                    OpenHandChoiceModal(handItems, usedHands, handCapacity);
                })
                {
                    name = "resolve-hand-items",
                    text = _text.Get("p23h_hand_choice_btn")
                });
            }

            foreach (ClientSeatState seat in state.Seats)
            {
                if (seat.Id == state.View.Viewer || seat.IsBot || (seat.Control == 0 && !seat.HasTakeoverVote)) continue;
                if (seat.Control == 1 || seat.HasTakeoverVote)
                {
                    var tid = seat.Id;
                    if (seat.HasTakeoverVote)
                    {
                        _actions.Add(new Label(seat.Name + ": bot devri oylaması açık")
                            { name = "takeover-status-" + tid.Value });
                        _actions.Add(new Button(() =>
                        {
                            GameAudio.Play(SoundEffect.UiClick);
                            _commands.TrySend(new MatchCommand(MatchCommandKind.VoteForBot, target: tid, value: 1));
                        })
                        {
                            name = "vote-bot-" + tid.Value,
                            text = string.Format(_text.Get("p23h_vote_bot_btn"), seat.Name)
                        });
                        _actions.Add(new Button(() => _commands.TrySend(new MatchCommand(
                            MatchCommandKind.VoteForBot, target: tid, value: 0)))
                            { name = "vote-wait-" + tid.Value, text = "Oyuncuyu bekle" });
                    }
                    else _actions.Add(new Label(seat.Name + ": yeniden bağlanması bekleniyor")
                        { name = "takeover-status-" + tid.Value });
                }
                else if (seat.Control == 2)
                    _actions.Add(new Label(seat.Name + ": geçici bot oynuyor")
                        { name = "takeover-status-" + seat.Id.Value });
            }
        }

        private void OpenHandChoiceModal(VisibleCard[] handItems, int usedHands, int capacity)
        {
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "hand-choice-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p23h_hand_choice_title")) { enableRichText = false });
            var selected = new HashSet<CardInstanceId>();
            Button confirm = null;
            void RefreshConfirm()
            {
                int freed = handItems.Where(c => selected.Contains(c.Id))
                    .Sum(c => _definition(c)?.Slot == CardSlot.Hand2 ? 2 : 1);
                confirm?.SetEnabled(selected.Count > 0 && (usedHands - freed) <= capacity);
            }
            foreach (VisibleCard item in handItems)
            {
                var def = _definition(item);
                var iid = item.Id;
                int cost = def?.Slot == CardSlot.Hand2 ? 2 : 1;
                var toggle = new Toggle($"{def?.TitleTr ?? item.CardId} ({cost} El)") { name = "hand-fold-" + iid.Value };
                toggle.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue) selected.Add(iid);
                    else selected.Remove(iid);
                    RefreshConfirm();
                });
                page.Add(toggle);
            }
            confirm = new Button(() =>
            {
                int freed = handItems.Where(c => selected.Contains(c.Id))
                    .Sum(c => _definition(c)?.Slot == CardSlot.Hand2 ? 2 : 1);
                if (selected.Count == 0 || (usedHands - freed) > capacity) return;
                GameAudio.Play(SoundEffect.Equip);
                _commands.TrySend(new MatchCommand(MatchCommandKind.SelectHandItems,
                    cards: selected.Select(id => new MatchCardSelection(id)).ToArray()));
                CloseDetail();
            })
            {
                name = "hand-choice-confirm",
                text = _text.Get("p23h_hand_choice_confirm")
            };
            confirm.SetEnabled(false);
            page.Add(confirm);
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenItemTargetModal(VisibleCard sourceCard, MatchCommandKind kind, bool includeBackpack)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "item-target-modal" };
            page.AddToClassList("item-target-modal");
            page.AddToClassList("detail-page");
            var srcDef = _definition(sourceCard);
            page.Add(new Label((srcDef?.TitleTr ?? sourceCard.CardId)) { enableRichText = false });
            var items = _state.View.Cards.Where(c => c.OwnerId == _state.View.Viewer &&
                    (c.Zone == CardZone.Equipped || (includeBackpack && c.Zone == CardZone.InBackpack) ||
                     (kind == MatchCommandKind.AttachCheat && c.Zone == CardZone.InHand)) &&
                    _definition(c)?.Category == CardCategory.Equipment &&
                    (kind != MatchCommandKind.AttachCheat || !c.Cheated)).ToArray();
            if (items.Length == 0) page.Add(new Label("Uygun eşyan yok. Hile! için elindeki, kuşandığın veya çantandaki bir eşyayı seçebilirsin."));
            foreach (VisibleCard item in items)
            {
                var targetId = item.Id;
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.Equip);
                    _commands.TrySend(new MatchCommand(kind, sourceCard.Id, targetId));
                    CloseDetail();
                }) { name = "item-target-" + item.Id.Value, text = _definition(item)?.TitleTr ?? item.CardId });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenCursedTargetModal(VisibleCard ringCard)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "cleanse-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("table_cleanse_item")) { enableRichText = false });
            foreach (VisibleCard item in _state.View.Cards.Where(c => c.Cursed))
            {
                var targetId = item.Id;
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.Victory);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.CleanseItem, ringCard.Id, targetId));
                    CloseDetail();
                }) { name = "cleanse-target-" + item.Id.Value, text = _definition(item)?.TitleTr ?? item.CardId });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void ShowVictoryScreen(ClientMatchState state)
        {
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "victory-screen" };
            page.AddToClassList("detail-page");
            page.style.alignItems = Align.Center;
            page.style.paddingTop = 28;
            page.style.paddingBottom = 28;
            page.style.paddingLeft = 36;
            page.style.paddingRight = 36;

            var title = new Label(_text.Get("victory_banner"));
            title.style.fontSize = 46;
            title.style.color = new Color(1f, 0.85f, 0.35f);
            if (TableArt.TitleFont != null) title.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            page.Add(title);

            var sorted = state.Seats.OrderByDescending(s => s.Level).ThenByDescending(s => s.GearBonus).ToArray();
            var winner = sorted.FirstOrDefault();
            if (winner != null)
            {
                var avatar = TableArt.Avatar(winner.Avatar);
                avatar.style.width = avatar.style.height = 112;
                avatar.style.marginTop = 10;
                avatar.style.marginBottom = 8;
                page.Add(avatar);
                var winLbl = new Label(string.Format(_text.Get("victory_winner_fmt"), winner.Name)) { name = "victory-winner" };
                winLbl.style.fontSize = 22;
                page.Add(winLbl);
            }

            var heading = new Label(_text.Get("victory_standings"));
            heading.style.marginTop = 14;
            heading.style.fontSize = 18;
            page.Add(heading);
            for (int i = 0; i < sorted.Length; i++)
            {
                var s = sorted[i];
                var row = new Label($"{i + 1}. {s.Name}  ·  Sv. {s.Level}  ·  Ekipman +{s.GearBonus}");
                row.style.fontSize = 16;
                page.Add(row);
            }
            var home = new Button(() => { GameAudio.Play(SoundEffect.UiClick); _disconnect?.Invoke(); })
            {
                name = "victory-home",
                text = _text.Get("back_home")
            };
            home.style.marginTop = 18;
            page.Add(home);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void AddClassAbilityControls(ClientMatchState state, VisibleCard[] ownHand)
        {
            CombatState combat = state.Combat;
            var equippedClasses = new HashSet<string>(StringComparer.Ordinal);
            foreach (VisibleCard c in state.View.Cards.Where(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped))
            {
                CardDefinition def = _definition(c);
                if (def?.Category == CardCategory.Class && !string.IsNullOrEmpty(def.SpecialHandlerId))
                    equippedClasses.Add(def.SpecialHandlerId);
            }

            bool isFighter = combat.Owner == state.View.Viewer || combat.Helper == state.View.Viewer;
            VisibleCard[] combatMonsters = state.View.Cards
                .Where(c => c.Zone == CardZone.InCombat &&
                    (_definition(c)?.Category == CardCategory.Monster ||
                     _definition(c)?.SpecialHandlerId is "mommy_spawn_twin_plus_10" or "mate_clone_monster"))
                .ToArray();
            bool isUndead = combatMonsters.Any(c => _definition(c)?.Tags.IsUndead == true);

            bool showWarrior = isFighter && equippedClasses.Contains("class_warrior") &&
                combat.Stage is CombatStage.Decision or CombatStage.VictoryWindow && ownHand.Length > 0;
            bool hasBlessedMallet = state.View.Cards.Any(c =>
                c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped && !c.Cursed &&
                _definition(c)?.SpecialHandlerId == "grant_cleric_turning_ability");
            bool showCleric = isFighter && (equippedClasses.Contains("class_cleric") || hasBlessedMallet) && isUndead &&
                combat.Stage is CombatStage.Decision or CombatStage.VictoryWindow && ownHand.Length > 0;
            bool showCharm = isFighter && equippedClasses.Contains("class_wizard") &&
                combat.Stage == CombatStage.Decision && ownHand.Length >= 3;
            bool showFlight = (combat.EscapingPlayer ?? combat.Owner) == state.View.Viewer && equippedClasses.Contains("class_wizard") &&
                combat.Stage == CombatStage.EscapeWindow && ownHand.Length > 0;
            bool showBackstab = !isFighter && equippedClasses.Contains("class_thief") &&
                combat.Stage is CombatStage.Decision or CombatStage.VictoryWindow && ownHand.Length > 0;

            int viewerLvNow = state.Seats.FirstOrDefault(seat => seat.Id == state.View.Viewer)?.Level ?? 1;
            bool viewerIsElf = state.View.Cards.Any(identity => identity.OwnerId == state.View.Viewer &&
                identity.Zone == CardZone.Equipped && _definition(identity)?.SpecialHandlerId == "race_elf");
            bool showMonsterSpecial = combat.Owner == state.View.Viewer &&
                combat.Stage == CombatStage.Decision &&
                combatMonsters.Any(m =>
                {
                    var mDef = _definition(m);
                    if (mDef?.SpecialHandlerId is
                        "amazon_skip_female_grant_treasure" or "lawyers_skip_thief_swap_2" or
                        "stoned_golem_non_halfling_can_wave_and_pass" or "cleric_chase_away_for_treasure" or
                        "plague_rats_flee_from_orc" or "psycho_squirrel_skip_female_or_spiked_codpiece")
                        return true;
                    return mDef?.MonsterData?.WillNotPursueLevelLte is int maxLv &&
                        viewerLvNow <= maxLv && !(m.CardId == "base_squidzilla" && viewerIsElf);
                });
            VisibleCard ratStick = state.View.Cards.FirstOrDefault(c =>
                c.OwnerId == state.View.Viewer && c.Zone is (CardZone.Equipped or CardZone.InBackpack) &&
                _definition(c)?.SpecialHandlerId == "rat_on_a_stick_escape_lte_8");
            bool showRatStick = isFighter && ratStick.Id.Value != 0 &&
                combat.Stage is (CombatStage.Decision or CombatStage.EscapeWindow) &&
                combatMonsters.All(m => (_definition(m)?.MonsterData?.MonsterLevel ?? 99) <= 8);

            if (!showWarrior && !showCleric && !showCharm && !showFlight && !showBackstab && !showMonsterSpecial && !showRatStick) return;

            DropdownField discardDd = null;
            if (showWarrior || showCleric || showFlight || showBackstab)
            {
                var lbl = new Label(_text.Get("ability_discard_label")) { name = "ability-discard-label" };
                lbl.style.marginLeft = 10;
                lbl.style.marginRight = 4;
                lbl.style.color = new Color(1f, 0.9f, 0.65f);
                _actions.Add(lbl);
                var names = ownHand.Select(c => _definition(c)?.TitleTr ?? c.CardId).ToList();
                discardDd = new DropdownField(names, 0) { name = "ability-discard" };
                discardDd.tooltip = "Sınıf yeteneği için elden atılacak kartı seç";
                discardDd.style.minWidth = 120;
                discardDd.style.marginRight = 4;
                _actions.Add(discardDd);
            }

            CardInstanceId SelectedDiscard()
            {
                int idx = discardDd == null ? 0 : Math.Clamp(discardDd.index, 0, ownHand.Length - 1);
                return ownHand[idx].Id;
            }

            if (showWarrior)
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.Equip);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, SelectedDiscard(),
                        value: (int)ClassAbilityKind.WarriorBerserk));
                }) { name = "ability-warrior", text = _text.Get("ability_warrior") });

            if (showCleric)
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.Equip);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, SelectedDiscard(),
                        value: (int)ClassAbilityKind.ClericTurning));
                }) { name = "ability-cleric", text = _text.Get("ability_cleric") });

            if (showCharm)
                _actions.Add(new Button(() =>
                {
                    if (combatMonsters.Length > 1)
                    {
                        OpenCharmMonsterPicker(combatMonsters);
                        return;
                    }
                    GameAudio.Play(SoundEffect.CardPlay);
                    CardInstanceId targetMonster = combatMonsters.Length == 1 ? combatMonsters[0].Id : combat.Monster;
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, targetMonster,
                        value: (int)ClassAbilityKind.WizardCharm));
                }) { name = "ability-wizard-charm", text = _text.Get("ability_wizard_charm") });

            if (showFlight)
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.EscapeDice);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, SelectedDiscard(),
                        value: (int)ClassAbilityKind.WizardFlight));
                }) { name = "ability-wizard-flight", text = _text.Get("ability_wizard_flight") });

            if (showBackstab)
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CombatStart);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, SelectedDiscard(),
                        target: combat.Owner, value: (int)ClassAbilityKind.ThiefBackstab));
                }) { name = "ability-thief-backstab", text = _text.Get("ability_thief_backstab") });

            if (showMonsterSpecial)
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    if (equippedClasses.Contains("class_thief") && combatMonsters.Any(monster =>
                        _definition(monster)?.SpecialHandlerId == "lawyers_skip_thief_swap_2"))
                    { OpenLawyersChoice(state); return; }
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility,
                        value: (int)ClassAbilityKind.MonsterSpecialAction));
                }) { name = "ability-monster-special", text = _text.Get("p22_monster_special") });

            if (showRatStick)
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.EscapeDice);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, ratStick.Id,
                        value: (int)ClassAbilityKind.MonsterSpecialAction));
                }) { name = "ability-rat-stick", text = _text.Get("p22_rat_on_a_stick") });
        }

        private void AddDiceActionControls(ClientMatchState state, VisibleCard[] ownHand)
        {
            CombatState combat = state.Combat;
            if (combat == null || combat.Stage != CombatStage.EscapeWindow) return;
            bool isFighter = (combat.EscapingPlayer ?? combat.Owner) == state.View.Viewer;
            int total = combat.Die + combat.EscapeModifier;

            VisibleCard loadedDie = ownHand.FirstOrDefault(c =>
                _definition(c)?.SpecialHandlerId == "loaded_die_set_face");
            if (isFighter && loadedDie.Id.Value != 0)
            {
                var faces = Enumerable.Range(1, 6).Select(f => f.ToString()).ToList();
                var faceDd = new DropdownField(faces, 5) { name = "loaded-die-face" };
                faceDd.style.minWidth = 56;
                faceDd.style.marginLeft = 8;
                faceDd.style.marginRight = 4;
                _actions.Add(faceDd);
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.EscapeDice);
                    int face = Math.Clamp(faceDd.index + 1, 1, 6);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.ModifyEscapeDie, loadedDie.Id, value: face));
                }) { name = "play-loaded-die", text = _text.Get("dice_loaded_play") });
            }

            VisibleCard glue = ownHand.FirstOrDefault(c =>
                _definition(c)?.SpecialHandlerId == "flask_of_glue_reroll");
            if (glue.Id.Value != 0 && combat.EscapeRollSucceeded)
            {
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.EscapeDice);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.ModifyEscapeDie, glue.Id, value: 0));
                }) { name = "play-flask-glue", text = _text.Get("dice_glue_reroll") });
            }

            bool isHalfling = state.View.Cards.Any(c =>
                c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                _definition(c)?.SpecialHandlerId == "race_halfling");
            if (isFighter && isHalfling && !combat.EscapeRollSucceeded && ownHand.Length > 0)
            {
                var names = ownHand.Select(c => _definition(c)?.TitleTr ?? c.CardId).ToList();
                var discardDd = new DropdownField(names, 0) { name = "halfling-discard" };
                discardDd.style.minWidth = 110;
                discardDd.style.marginLeft = 8;
                discardDd.style.marginRight = 4;
                _actions.Add(discardDd);
                _actions.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.EscapeDice);
                    int idx = Math.Clamp(discardDd.index, 0, ownHand.Length - 1);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.ModifyEscapeDie, ownHand[idx].Id, value: 0));
                }) { name = "halfling-reroll", text = _text.Get("dice_halfling_reroll") });
            }
        }

        private void AddGoUpLevelButton(VisualElement actions, VisibleCard card, CardDefinition def, ClientMatchState state)
        {
            int viewerLevel = state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer)?.Level ?? 1;
            var btn = AddButton(actions, "table_go_up_level", () =>
            {
                if (def.SpecialHandlerId == "steal_level_from_target")
                    OpenStealLevelModal(card);
                else if (def.SpecialHandlerId == "gual_or_discard_hand_for_2")
                    OpenGualDiscardChoiceModal(card, def, state);
                else
                {
                    GameAudio.Play(SoundEffect.Victory);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlayGoUpLevel, card.Id));
                }
            });
            if (viewerLevel >= 9)
            {
                btn.SetEnabled(false);
                btn.tooltip = "9. seviyeden 10. seviyeye kartla çıkılamaz.";
            }
        }

        private void OpenGualDiscardChoiceModal(VisibleCard card, CardDefinition def, ClientMatchState state)
        {
            if (state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "gual-discard-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(string.Format(_text.Get("gual_discard_choice_title"), def?.TitleTr ?? card.CardId)) { enableRichText = false });

            int otherHand = state.View.Cards.Count(c =>
                c.OwnerId == state.View.Viewer && c.Zone == CardZone.InHand && c.Id != card.Id);

            var oneBtn = new Button(() =>
            {
                GameAudio.Play(SoundEffect.Victory);
                _commands.TrySend(new MatchCommand(MatchCommandKind.PlayGoUpLevel, card.Id, value: 1));
                CloseDetail();
            }) { name = "gual-choice-1", text = _text.Get("gual_choice_one") };
            page.Add(oneBtn);

            var twoBtn = new Button(() =>
            {
                GameAudio.Play(SoundEffect.Victory);
                _commands.TrySend(new MatchCommand(MatchCommandKind.PlayGoUpLevel, card.Id, value: 2));
                CloseDetail();
            })
            {
                name = "gual-choice-2",
                text = string.Format(_text.Get("gual_choice_two"), otherHand)
            };
            twoBtn.SetEnabled(otherHand >= 3);
            if (otherHand < 3) twoBtn.tooltip = _text.Get("gual_choice_need_3");
            page.Add(twoBtn);

            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void AddClericResurrectButton(ClientMatchState state, VisibleCard[] ownHand, bool isKick)
        {
            if (ownHand == null || ownHand.Length == 0) return;
            bool isCleric = state.View.Cards.Any(c =>
                c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                _definition(c)?.SpecialHandlerId == "class_cleric");
            if (!isCleric) return;

            var doorPile = state.Piles.FirstOrDefault(p => p.Kind == CardDeckType.Door);
            if (doorPile?.TopDiscard == null || !doorPile.TopDiscard.HasValue) return;
            VisibleCard topDiscard = doorPile.TopDiscard.Value;

            var btn = new Button(() =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                OpenClericResurrectModal(topDiscard, ownHand);
            })
            {
                name = "cleric-resurrect",
                text = _text.Get(isKick ? "cleric_resurrect_kick" : "cleric_resurrect_loot")
            };
            btn.style.marginRight = 6;
            _actions.Add(btn);
        }

        private void OpenClericResurrectModal(VisibleCard topDiscard, VisibleCard[] ownHand)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "cleric-resurrect-modal" };
            page.AddToClassList("detail-page");
            string topTitle = _definition(topDiscard)?.TitleTr ?? topDiscard.CardId;
            page.Add(new Label(string.Format(_text.Get("cleric_resurrect_title"), topTitle)) { enableRichText = false });
            page.Add(new Label(_text.Get("cleric_resurrect_pick")) { enableRichText = false });
            foreach (VisibleCard c in ownHand)
            {
                var cardId = c.Id;
                string title = _definition(c)?.TitleTr ?? c.CardId;
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.ClericResurrect, cardId));
                    CloseDetail();
                }) { name = "resurrect-discard-" + cardId.Value, text = title });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenHelpMeOutModal(VisibleCard helpCard, ClientMatchState state)
        {
            if (state?.Combat == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "help-me-out-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("help_me_out_title")) { enableRichText = false });

            int deficit = state.Combat.MonsterPower - state.Combat.PlayerPower + (state.Combat.WinsTies ? 0 : 1);
            var candidates = state.View.Cards
                .Where(c => c.OwnerId.HasValue && c.OwnerId.Value != state.View.Viewer &&
                    c.Zone is CardZone.Equipped or CardZone.InBackpack &&
                    !c.Cursed && !c.Cheated && !c.HirelingCarried &&
                    _definition(c)?.Category == CardCategory.Equipment &&
                    (_definition(c)?.Bonus?.BaseBonus ?? 0) >= deficit)
                .ToArray();

            if (candidates.Length == 0)
            {
                page.Add(new Label(_text.Get("help_me_out_empty")) { enableRichText = false });
            }
            else
            {
                foreach (VisibleCard item in candidates)
                {
                    var itemId = item.Id;
                    var itemDef = _definition(item);
                    string ownerName = state.Seats.FirstOrDefault(s => s.Id == item.OwnerId.Value)?.Name ?? "Oyuncu";
                    int bonus = itemDef?.Bonus?.BaseBonus ?? 0;
                    page.Add(new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.CardPlay);
                        _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, helpCard.Id, itemId, value: 0));
                        CloseDetail();
                    })
                    {
                        name = "help-me-pick-" + itemId.Value,
                        text = $"{ownerName} · {itemDef?.TitleTr ?? item.CardId} (+{bonus})"
                    });
                }
            }

            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenInterveneModal(ClientMatchState state)
        {
            if (state?.Combat == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "intervene-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("intervene_modal_title")) { enableRichText = false });

            var hand = state.View.Cards
                .Where(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.InHand)
                .ToArray();
            var activeMonster = state.View.Cards.FirstOrDefault(c => c.Id == state.Combat.Monster);
            int baseLv = activeMonster.Id.Value != 0 ? (_definition(activeMonster)?.MonsterData?.MonsterLevel ?? 99) : 99;
            bool isBaby = state.View.Cards.Any(c => c.Zone == CardZone.InCombat && c.CardId == "base_baby");
            bool isEscape = state.Combat.Stage == CombatStage.EscapeWindow;
            int escapeTotal = state.Combat.Die + state.Combat.EscapeModifier;
            int added = 0;

            foreach (VisibleCard c in hand)
            {
                var def = _definition(c);
                if (def == null) continue;
                var cid = c.Id;

                if (!isEscape)
                {
                    if (def.Category == CardCategory.Enhancer && def.EnhancerData != null && string.IsNullOrEmpty(def.SpecialHandlerId))
                    {
                        int d = def.EnhancerData.MonsterLevelDelta;
                        string deltaText = d >= 0 ? "+" + d : d.ToString();
                        page.Add(new Button(() => { SendCombatCard(cid, 1); CloseDetail(); })
                        {
                            name = "intervene-card-" + cid.Value,
                            text = $"{def.TitleTr} ({deltaText} canavar)"
                        });
                        added++;
                    }
                    else if (def.Category == CardCategory.Enhancer && def.SpecialHandlerId == "mommy_spawn_twin_plus_10" && (baseLv <= 5 || isBaby))
                    {
                        page.Add(new Button(() => { SendCombatCard(cid, 1); CloseDetail(); })
                        {
                            name = "intervene-card-" + cid.Value,
                            text = string.Format(_text.Get("combat_play_mommy"), baseLv + 10)
                        });
                        added++;
                    }
                    else if (def.Category == CardCategory.Enhancer && def.SpecialHandlerId == "mate_clone_monster")
                    {
                        page.Add(new Button(() => { SendCombatCard(cid, 1); CloseDetail(); })
                        {
                            name = "intervene-card-" + cid.Value,
                            text = string.Format(_text.Get("combat_play_mate"), state.Combat.MonsterPower)
                        });
                        added++;
                    }
                    else if (def.Category == CardCategory.Special && def.SpecialHandlerId == "wandering_monster_add")
                    {
                        var handMonsters = hand.Where(m => _definition(m)?.Category == CardCategory.Monster).ToArray();
                        if (handMonsters.Length > 0)
                        {
                            var wanderingCard = c;
                            page.Add(new Button(() =>
                            {
                                CloseDetail();
                                if (handMonsters.Length == 1)
                                {
                                    GameAudio.Play(SoundEffect.CombatStart);
                                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, wanderingCard.Id, handMonsters[0].Id, value: 1));
                                }
                                else
                                {
                                    OpenWanderingMonsterModal(wanderingCard, handMonsters);
                                }
                            })
                            {
                                name = "intervene-card-" + cid.Value,
                                text = _text.Get("combat_wandering_monster")
                            });
                            added++;
                        }
                    }
                    else if (def.Category == CardCategory.Monster && def.Tags.IsUndead &&
                        HasUndeadCombatMonster(state))
                    {
                        page.Add(new Button(() =>
                        {
                            CloseDetail();
                            GameAudio.Play(SoundEffect.CombatStart);
                            _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, cid, value: 1));
                        })
                        {
                            name = "intervene-card-" + cid.Value,
                            text = "Yaşayan Ölü Ekle: " + def.TitleTr
                        });
                        added++;
                    }
                    else if (def.Category == CardCategory.OneShot && def.TimingWindow == CardTimingWindow.AnyCombat &&
                             ((def.Bonus != null && def.Bonus.BaseBonus > 0 &&
                               (string.IsNullOrEmpty(def.SpecialHandlerId) || def.SpecialHandlerId == "potion_of_halitosis_instakill_nose")) ||
                              def.SpecialHandlerId == "yuppie_water_per_elf_plus_2"))
                    {
                        int b = def.Bonus?.BaseBonus ?? 2;
                        page.Add(new Button(() => { SendCombatCard(cid, 1); CloseDetail(); })
                        {
                            name = "intervene-card-" + cid.Value,
                            text = $"{def.TitleTr} → Canavara (+{b})"
                        });
                        page.Add(new Button(() => { SendCombatCard(cid, 0); CloseDetail(); })
                        {
                            name = "intervene-card-player-" + cid.Value,
                            text = $"{def.TitleTr} → Oyuncuya (+{b})"
                        });
                        added++;
                    }
                }
                else if (def.SpecialHandlerId == "flask_of_glue_reroll" && escapeTotal >= 5)
                {
                    page.Add(new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.EscapeDice);
                        _commands.TrySend(new MatchCommand(MatchCommandKind.ModifyEscapeDie, cid, value: 0));
                        CloseDetail();
                    })
                    {
                        name = "intervene-card-" + cid.Value,
                        text = _text.Get("dice_glue_reroll")
                    });
                    added++;
                }

                if (IsSupportedCurseDef(def))
                {
                    var owner = state.Combat.Owner;
                    page.Add(new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.CardPlay);
                        _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCurse, cid, target: owner));
                        CloseDetail();
                    })
                    {
                        name = "intervene-card-" + cid.Value,
                        text = $"Lanet: {def.TitleTr}"
                    });
                    added++;
                }
            }

            if (added == 0)
                page.Add(new Label(_text.Get("intervene_modal_empty")) { enableRichText = false });

            var passBtn = new Button(() =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                _commands.TrySend(new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 0));
                CloseDetail();
            }) { name = "intervene-pass", text = _text.Get("combat_continue") };
            page.Add(passBtn);

            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenStealLevelModal(VisibleCard card)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "steal-level-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("gual_steal_title")) { enableRichText = false });
            foreach (ClientSeatState seat in _state.Seats.Where(s => s.Id != _state.View.Viewer && !s.Dead))
            {
                var targetId = seat.Id;
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.Victory);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlayGoUpLevel, card.Id, target: targetId));
                    CloseDetail();
                }) { name = "steal-target-" + seat.Id.Value, text = seat.Name + " (Sv. " + seat.Level + ")" });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void AddPaket21CombatActions(VisualElement actions, VisibleCard card, CardDefinition def, ClientMatchState state)
        {
            if (def == null || state?.Combat == null) return;
            string h = def.SpecialHandlerId;
            bool isFighter = state.Combat.Owner == state.View.Viewer || state.Combat.Helper == state.View.Viewer;
            if (h == "friendly_loot_or_2d6_fight")
            {
                actions.Add(new Button(() => SendCombatCard(card.Id, 0)) { name = "combat-friendly-loot", text = _text.Get("p21_friendly_loot") });
                actions.Add(new Button(() => SendCombatCard(card.Id, 1)) { name = "combat-friendly-fight", text = _text.Get("p21_friendly_fight") });
            }
            else if (h == "out_to_lunch_remove_all_draw_2")
                actions.Add(new Button(() => SendCombatCard(card.Id, 0)) { name = "combat-out-to-lunch", text = _text.Get("p21_out_to_lunch") });
            else if (h == "friendship_potion_remove_all_no_reward")
                actions.Add(new Button(() => SendCombatCard(card.Id, 0)) { name = "combat-friendship", text = _text.Get("p21_friendship") });
            else if (h == "pollymorph_monster_keep_treasure")
                actions.Add(new Button(() => SendCombatCard(card.Id, 0)) { name = "combat-pollymorph", text = _text.Get("p21_pollymorph") });
            else if (h == "dead_remove_monster_keep_treasure")
                actions.Add(new Button(() => SendCombatCard(card.Id, 0)) { name = "combat-dead", text = _text.Get("p21_dead") });
            else if (h == "magic_lamp_remove_monster_keep_treasure" && state.Combat.Owner == state.View.Viewer)
                actions.Add(new Button(() => SendCombatCard(card.Id, 0)) { name = "combat-magic-lamp", text = _text.Get("p21_magic_lamp") });
            else if (h == "potion_of_disbelief_multi_monster_treasure")
                actions.Add(new Button(() => SendCombatCard(card.Id, 0)) { name = "combat-disbelief", text = _text.Get("p21_disbelief") });
            else if (h == "dead_broke_zero_treasures")
                actions.Add(new Button(() => SendCombatCard(card.Id, 1)) { name = "combat-dead-broke", text = _text.Get("p21_dead_broke") });
            else if (h == "force_flee_even_if_winning")
                actions.Add(new Button(() => SendCombatCard(card.Id, 1)) { name = "combat-cowardice", text = _text.Get("p21_cowardice") });
            else if ((h is "auto_escape_1_or_2" or "auto_escape_unblockable_1_or_2" && isFighter) ||
                (h == "auto_escape_self" && state.Combat.Stage == CombatStage.EscapeWindow &&
                 (state.Combat.EscapingPlayer ?? state.Combat.Owner) == state.View.Viewer &&
                 !state.Combat.EscapeRollSucceeded))
                actions.Add(new Button(() => SendCombatCard(card.Id, 0)) { name = "combat-auto-escape", text = _text.Get("p21_auto_escape") });
            else if (h == "trojan_horse" && state.Combat.Owner != state.View.Viewer)
                actions.Add(new Button(() => SendCombatCard(card.Id, 1)) { name = "combat-trojan", text = _text.Get("p21_trojan") });
            else if (h == "cancel_any_curse")
            {
                if (HasActiveCrawlingHand(state) && state.Combat.Stage is (CombatStage.Decision or CombatStage.VictoryWindow))
                    actions.Add(new Button(() => OpenWishingRingChoiceModal(card, state))
                    { name = "special-wishing-ring", text = _text.Get("p21_wishing_ring") });
                else
                    actions.Add(new Button(() => _commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, card.Id, target: state.View.Viewer)))
                    { name = "special-wishing-ring", text = _text.Get("p21_wishing_ring") });
            }
            else if (h == "retrieve_any_card_from_discard")
                actions.Add(new Button(() => OpenWandOfDowsingModal(card)) { name = "special-wand-dowsing", text = _text.Get("p21_wand_dowsing") });
            else if (h == "illusion_swap_monster")
            {
                var handMonsters = state.View.Cards
                    .Where(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.InHand &&
                        _definition(c)?.Category == CardCategory.Monster)
                    .ToArray();
                if (handMonsters.Length > 0)
                    actions.Add(new Button(() => OpenIllusionModal(card, handMonsters)) { name = "combat-illusion", text = _text.Get("p21_illusion") });
            }
            else if (h == "transferral_potion")
            {
                if (state.Seats.Any(s => !s.Dead && s.Id != state.Combat.Owner))
                    actions.Add(new Button(() => OpenTransferralModal(card)) { name = "combat-transferral", text = _text.Get("p21_transferral") });
            }
            else if (h == "discard_target_clothing_or_armor")
            {
                var targets = state.View.Cards.Where(c =>
                    c.Zone == CardZone.Equipped && c.OwnerId.HasValue &&
                    (c.OwnerId.Value == state.Combat.Owner || c.OwnerId.Value == state.Combat.Helper) &&
                    _definition(c) is CardDefinition d &&
                    d.Category == CardCategory.Equipment &&
                    d.Slot is not (CardSlot.Hand1 or CardSlot.Hand2) &&
                    (d.Slot is CardSlot.Armor or CardSlot.Head or CardSlot.Footwear || d.Tags.IsClothingOrArmor)).ToArray();
                if (targets.Length > 0)
                    actions.Add(new Button(() => OpenItchingPowderModal(card, targets)) { name = "combat-itching", text = _text.Get("p21_itching") });
            }
            else if (h == "annihilation_exile_or_cancel")
            {
                if (state.View.Cards.Any(c => c.Zone is CardZone.Equipped or CardZone.InBackpack or CardZone.InCombat or CardZone.RevealedOnTable))
                    actions.Add(new Button(() => OpenAnnihilationModal(card)) { name = "special-annihilation", text = _text.Get("p21_annihilation") });
            }
        }

        private void AddPaket21GeneralActions(VisualElement actions, VisibleCard card, CardDefinition def, ClientMatchState state, bool ownTurn)
        {
            AddMapAction(actions, card, def, state, ownTurn);
            if (def == null) return;
            string h = def.SpecialHandlerId;
            if (h == "cancel_any_curse")
                actions.Add(new Button(() => OpenRingCursePicker(card))
                { name = "special-wishing-ring", text = _text.Get("p21_wishing_ring") });
            else if (h == "retrieve_any_card_from_discard")
                actions.Add(new Button(() => OpenWandOfDowsingModal(card)) { name = "special-wand-dowsing", text = _text.Get("p21_wand_dowsing") });
            else if (ownTurn && h == "hoard_draw_3_closed_announced")
                actions.Add(new Button(() => _commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, card.Id)))
                { name = "special-hoard", text = _text.Get("p21_hoard") });
            else if (ownTurn && def.CardId == "base_really_impressive_title")
                actions.Add(new Button(() => _commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, card.Id)))
                { name = "special-title-equip", text = _text.Get("p21_title_equip") });
            else if (ownTurn && h == "deck_of_too_many_things_swap")
            {
                if (state.View.Cards.Any(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.InHand && c.Id != card.Id))
                    actions.Add(new Button(() => OpenDeckSwapModal(card)) { name = "special-deck-swap", text = _text.Get("p21_deck_swap") });
            }
            else if (h == "annihilation_exile_or_cancel")
            {
                if (state.View.Cards.Any(c => c.Zone is CardZone.Equipped or CardZone.InBackpack or CardZone.InCombat or CardZone.RevealedOnTable))
                    actions.Add(new Button(() => OpenAnnihilationModal(card)) { name = "special-annihilation", text = _text.Get("p21_annihilation") });
            }
        }

        private void AddOutOfCombatTradeAndThiefControls(ClientMatchState state, VisibleCard[] ownHand)
        {
            ClientSeatState viewerSeat = state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer);
            if (viewerSeat == null || viewerSeat.Dead) return;
            bool canTrade = state.Phase is TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor or
                TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate or
                TurnPhase.Charity or TurnPhase.TurnEndAutosave;
            bool blockedByPostCombatHandLimit = state.ActivePlayer == state.View.Viewer &&
                state.Phase == TurnPhase.PostActionAndTradeGate &&
                ComputePostActionExcess(state, ownHand) > 0;
            bool blockedByActiveCharity = state.ActivePlayer == state.View.Viewer && state.Phase == TurnPhase.Charity;
            if (canTrade && state.Seats.Any(seat => !seat.Dead && seat.Id != state.View.Viewer))
            {
                var tradeBtn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.UiClick);
                    OpenLiveTradePicker();
                }) { name = "action-trade", text = _text.Get("p23g_trade_btn") };
                if (blockedByPostCombatHandLimit || blockedByActiveCharity)
                {
                    tradeBtn.SetEnabled(false);
                    tradeBtn.tooltip = "Önce elindeki fazla kartları bağışlamalısın (5 / Cüce 6 kart sınırı).";
                }
                _actions.Add(tradeBtn);
            }

            bool isThief = state.View.Cards.Any(c =>
                c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                _definition(c)?.SpecialHandlerId == "class_thief");
            if (isThief && viewerSeat.Level > 1 && ownHand.Length > 0)
            {
                var blockedOwners = new HashSet<PlayerId>(state.View.Cards
                    .Where(c => c.OwnerId.HasValue && c.Zone == CardZone.Equipped && !c.Cursed &&
                        _definition(c)?.SpecialHandlerId == "block_thief_steal_and_backstab")
                    .Select(c => c.OwnerId.Value));
                var stealable = state.View.Cards
                    .Where(c => c.OwnerId.HasValue && c.OwnerId.Value != state.View.Viewer &&
                        !blockedOwners.Contains(c.OwnerId.Value) &&
                        state.Seats.Any(seat => seat.Id == c.OwnerId.Value && !seat.Dead) &&
                        c.Zone is (CardZone.Equipped or CardZone.InBackpack) &&
                        _definition(c) is CardDefinition def &&
                        def.Category == CardCategory.Equipment && !def.IsBig)
                    .ToArray();
                if (stealable.Length > 0)
                    _actions.Add(new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.UiClick);
                        OpenThiefStealModal(state, ownHand, stealable);
                    }) { name = "ability-thief-steal", text = _text.Get("p23g_thief_steal_btn") });
            }
        }

        private void OpenThiefStealModal(ClientMatchState state, VisibleCard[] ownHand, VisibleCard[] stealable)
        {
            if (state == null || ownHand.Length == 0 || stealable.Length == 0) return;
            _inventoryCards = null; _inspected = null; _hover.style.display = DisplayStyle.None; _detail.Clear();
            var page = new VisualElement { name = "thief-steal-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p23g_thief_steal_title")) { enableRichText = false });
            page.Add(new Label(_text.Get("p23g_thief_steal_discard")) { enableRichText = false });
            var discardNames = ownHand.Select(c => _definition(c)?.TitleTr ?? c.CardId).ToList();
            var discardDd = new DropdownField(discardNames, 0) { name = "thief-steal-discard" };
            page.Add(discardDd);
            foreach (VisibleCard item in stealable)
            {
                var def = _definition(item);
                var iid = item.Id;
                string ownerName = state.Seats.FirstOrDefault(s => s.Id == item.OwnerId)?.Name ?? "Oyuncu";
                page.Add(new Button(() =>
                {
                    int idx = Math.Clamp(discardDd.index, 0, ownHand.Length - 1);
                    GameAudio.Play(SoundEffect.CombatStart);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, ownHand[idx].Id, iid,
                        value: (int)ClassAbilityKind.ThiefSteal));
                    CloseDetail();
                }) { name = "thief-steal-pick-" + iid.Value, text = $"{ownerName}: {def?.TitleTr ?? item.CardId}" });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page); _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenTradeModal(ClientMatchState state) => OpenLiveTradePicker();

        private void OpenPitbullEscapeModal(VisibleCard[] poleItems)
        {
            if (_state == null) return;
            _inventoryCards = null; _inspected = null; _hover.style.display = DisplayStyle.None; _detail.Clear();
            var page = new VisualElement { name = "pitbull-escape-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p23g_pitbull_modal_title")) { enableRichText = false });
            foreach (VisibleCard item in poleItems)
            {
                var def = _definition(item);
                var iid = item.Id;
                string zoneLabel = item.Zone == CardZone.Equipped ? "Kuşanılmış"
                    : item.Zone == CardZone.InBackpack ? "Çanta" : "El";
                string label = $"{def?.TitleTr ?? item.CardId} ({zoneLabel})";
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.EscapeDice);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, iid,
                        value: (int)ClassAbilityKind.MonsterSpecialAction));
                    CloseDetail();
                }) { name = "pitbull-pick-" + iid.Value, text = label });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page); _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenWishingRingChoiceModal(VisibleCard ringCard, ClientMatchState state)
        {
            if (state == null) return;
            _inventoryCards = null; _inspected = null; _hover.style.display = DisplayStyle.None; _detail.Clear();
            var page = new VisualElement { name = "wishing-ring-choice-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p23g_wishing_choice_title")) { enableRichText = false });
            page.Add(new Button(() =>
            {
                GameAudio.Play(SoundEffect.CardPlay);
                SendCombatCard(ringCard.Id, 0);
                CloseDetail();
            }) { name = "wishing-choice-transform", text = _text.Get("p23g_wishing_choice_transform") });
            page.Add(new Button(() =>
            {
                GameAudio.Play(SoundEffect.CardPlay);
                OpenRingCursePicker(ringCard);
            }) { name = "wishing-choice-curse", text = _text.Get("p23g_wishing_choice_curse") });
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page); _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenIllusionModal(VisibleCard illusionCard, VisibleCard[] handMonsters)
        {
            if (_state == null) return;
            _inventoryCards = null; _inspected = null; _hover.style.display = DisplayStyle.None; _detail.Clear();
            var page = new VisualElement { name = "illusion-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p23f_illusion_title")) { enableRichText = false });
            foreach (VisibleCard m in handMonsters)
            {
                var def = _definition(m);
                var mid = m.Id;
                string label = def?.MonsterData != null ? $"{def.TitleTr} (Sv. {def.MonsterData.MonsterLevel})" : (def?.TitleTr ?? m.CardId);
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CombatStart);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, illusionCard.Id, mid, value: 1));
                    CloseDetail();
                }) { name = "illusion-pick-" + mid.Value, text = label });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page); _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenTransferralModal(VisibleCard potionCard)
        {
            if (_state?.Combat == null) return;
            _inventoryCards = null; _inspected = null; _hover.style.display = DisplayStyle.None; _detail.Clear();
            var page = new VisualElement { name = "transferral-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p23f_transferral_title")) { enableRichText = false });
            foreach (ClientSeatState seat in _state.Seats.Where(s => !s.Dead && s.Id != _state.Combat.Owner))
            {
                var tid = seat.Id;
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, potionCard.Id, target: tid, value: 1));
                    CloseDetail();
                }) { name = "transferral-pick-" + tid.Value, text = $"{seat.Name} (Sv. {seat.Level})" });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page); _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenItchingPowderModal(VisibleCard powderCard, VisibleCard[] targets)
        {
            if (_state == null) return;
            _inventoryCards = null; _inspected = null; _hover.style.display = DisplayStyle.None; _detail.Clear();
            var page = new VisualElement { name = "itching-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p23f_itching_title")) { enableRichText = false });
            foreach (VisibleCard item in targets)
            {
                var def = _definition(item);
                var iid = item.Id;
                string ownerName = _state.Seats.FirstOrDefault(s => s.Id == item.OwnerId)?.Name ?? "Oyuncu";
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, powderCard.Id, iid, value: 1));
                    CloseDetail();
                }) { name = "itching-pick-" + iid.Value, text = $"{ownerName}: {def?.TitleTr ?? item.CardId}" });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page); _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenAnnihilationModal(VisibleCard annCard)
        {
            if (_state == null) return;
            _inventoryCards = null; _inspected = null; _hover.style.display = DisplayStyle.None; _detail.Clear();
            var page = new VisualElement { name = "annihilation-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p23f_annihilation_title")) { enableRichText = false });
            var inPlay = _state.View.Cards
                .Where(c => c.Id != annCard.Id &&
                    c.Zone is CardZone.Equipped or CardZone.InBackpack or CardZone.InCombat or CardZone.RevealedOnTable)
                .ToArray();
            var scroll = new ScrollView();
            foreach (VisibleCard target in inPlay)
            {
                var def = _definition(target);
                var tid = target.Id;
                string ownerName = target.OwnerId.HasValue
                    ? (_state.Seats.FirstOrDefault(s => s.Id == target.OwnerId.Value)?.Name ?? "Masa")
                    : "Masa";
                scroll.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.BadStuff);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.Exile, annCard.Id, tid));
                    CloseDetail();
                }) { name = "annihilation-pick-" + tid.Value, text = $"{ownerName}: {def?.TitleTr ?? target.CardId}" });
            }
            page.Add(scroll);
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page); _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenDeckSwapModal(VisibleCard swapCard)
        {
            if (_state == null) return;
            _inventoryCards = null; _inspected = null; _hover.style.display = DisplayStyle.None; _detail.Clear();
            var page = new VisualElement { name = "deck-swap-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p23f_deck_swap_title")) { enableRichText = false });
            var hand = _state.View.Cards
                .Where(c => c.OwnerId == _state.View.Viewer && c.Zone == CardZone.InHand && c.Id != swapCard.Id)
                .ToArray();
            var selected = new HashSet<CardInstanceId>();
            int doorDraw = 0;
            var confirmBtn = new Button(() =>
            {
                if (selected.Count == 0) return;
                GameAudio.Play(SoundEffect.CardPlay);
                _commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, swapCard.Id,
                    value: Math.Clamp(doorDraw, 0, selected.Count),
                    cards: selected.Select(id => new MatchCardSelection(id))));
                CloseDetail();
            }) { name = "deck-swap-confirm" };
            void UpdateConfirm()
            {
                doorDraw = Math.Clamp(doorDraw, 0, selected.Count);
                confirmBtn.text = string.Format(_text.Get("p23f_deck_swap_confirm"), doorDraw, Math.Max(0, selected.Count - doorDraw));
                confirmBtn.SetEnabled(selected.Count > 0);
            }
            var scroll = new ScrollView();
            foreach (VisibleCard c in hand)
            {
                var def = _definition(c);
                var cid = c.Id;
                var toggle = new Toggle(def?.TitleTr ?? c.CardId) { name = "swap-pick-" + cid.Value };
                toggle.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue) selected.Add(cid);
                    else selected.Remove(cid);
                    UpdateConfirm();
                });
                scroll.Add(toggle);
            }
            page.Add(scroll);
            var splitRow = new VisualElement();
            splitRow.style.flexDirection = FlexDirection.Row;
            splitRow.style.justifyContent = Justify.SpaceBetween;
            splitRow.Add(new Button(() => { doorDraw = Math.Max(0, doorDraw - 1); UpdateConfirm(); }) { text = "-1 Kapı / +1 Hazine" });
            splitRow.Add(new Button(() => { doorDraw = Math.Min(selected.Count, doorDraw + 1); UpdateConfirm(); }) { text = "+1 Kapı / -1 Hazine" });
            page.Add(splitRow);
            StyleTableButton(confirmBtn, "btn_Default_Green_Large", lightText: true);
            page.Add(confirmBtn);
            UpdateConfirm();
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page); _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenLegacyWandOfDowsingModal(VisibleCard wandCard)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "wand-dowsing-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("p21_wand_pick_title")) { enableRichText = false });
            var discarded = _state.View.Cards.Where(c => c.Zone == CardZone.InDiscard && c.Id != wandCard.Id).ToArray();
            foreach (VisibleCard d in discarded)
            {
                var def = _definition(d);
                var targetId = d.Id;
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, wandCard.Id, targetId));
                    CloseDetail();
                }) { name = "wand-pick-" + d.Id.Value, text = def?.TitleTr ?? d.CardId });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenCharmMonsterPicker(VisibleCard[] combatMonsters)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "charm-monster-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("charm_pick_title")) { enableRichText = false });
            foreach (VisibleCard m in combatMonsters)
            {
                var def = _definition(m);
                var monsterId = m.Id;
                string label = def != null
                    ? (def.MonsterData != null ? $"{def.TitleTr} (Sv. {def.MonsterData.MonsterLevel}, {def.MonsterData.TreasuresReward} Hazine)" : def.TitleTr)
                    : m.CardId;
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, monsterId,
                        value: (int)ClassAbilityKind.WizardCharm));
                    CloseDetail();
                }) { name = "charm-monster-" + m.Id.Value, text = label });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenWanderingMonsterModal(VisibleCard wanderingCard, VisibleCard[] handMonsters)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "wandering-monster-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("wandering_pick_title")) { enableRichText = false });
            foreach (VisibleCard m in handMonsters)
            {
                var def = _definition(m);
                var monsterId = m.Id;
                string label = def != null && def.MonsterData != null
                    ? $"{def.TitleTr} (Sv. {def.MonsterData.MonsterLevel})"
                    : (def?.TitleTr ?? m.CardId);
                page.Add(new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CombatStart);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, wanderingCard.Id, monsterId, value: 1));
                    CloseDetail();
                }) { name = "wandering-monster-" + m.Id.Value, text = label });
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private VisualElement _deathLootOverlay;
        private string _deathLootFingerprint;

        private void UpdateDeathLootUi(ClientMatchState state)
        {
            if (state == null || state.Phase != TurnPhase.DeathLooting)
            {
                _deathLootFingerprint = null;
                if (_deathLootOverlay != null) _deathLootOverlay.style.display = DisplayStyle.None;
                return;
            }
            var pool = state.View.Cards.Where(c => c.Zone == CardZone.RevealedOnTable).ToArray();
            string fp = (state.DeathLootVictim?.Value ?? 0) + "/" + (state.DeathLootPicker?.Value ?? 0) + "/" +
                string.Join(",", pool.Select(c => c.Id.Value + ":" + c.DeckType)) + "/" +
                string.Join(",", state.Seats.Select(s => s.Id.Value + ":" + s.Level + ":" + s.Dead));
            if (fp == _deathLootFingerprint && _deathLootOverlay != null) return;
            _deathLootFingerprint = fp;
            if (_deathLootOverlay == null)
            {
                _deathLootOverlay = new VisualElement { name = "death-loot-overlay" };
                _deathLootOverlay.AddToClassList("death-loot-overlay");
                _mount.Add(_deathLootOverlay);
            }
            _deathLootOverlay.Clear();
            string victimName = state.Seats.FirstOrDefault(s => s.Id == state.DeathLootVictim)?.Name ?? "Oyuncu";
            bool isMyTurn = state.DeathLootPicker == state.View.Viewer;
            var title = new Label($"Ölüm Yağması — {victimName}") { enableRichText = false };
            title.AddToClassList("death-loot-title");
            if (TableArt.TitleFont != null) title.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            _deathLootOverlay.Add(title);

            var orderRow = new VisualElement();
            orderRow.AddToClassList("death-loot-order");
            var survivors = state.Seats.Where(s => !s.Dead).OrderByDescending(s => s.Level).ThenBy(s => s.Id.Value).ToArray();
            foreach (var seat in survivors)
            {
                bool current = state.DeathLootPicker == seat.Id;
                var chip = new Label($"{seat.Name} (Sv.{seat.Level})" + (current ? " · SEÇİYOR" : "")) { enableRichText = false };
                chip.AddToClassList("death-loot-order-chip");
                if (current) chip.AddToClassList("death-loot-order-current");
                orderRow.Add(chip);
            }
            _deathLootOverlay.Add(orderRow);

            var hint = new Label(isMyTurn
                ? "Sıra sende! Aşağıdaki kartlardan (Kapı veya Hazine) 1 tanesini seçerek al."
                : "Diğer oyuncular yüksek seviyeden düşüğe sırayla 1 kart seçiyor.") { enableRichText = false };
            hint.AddToClassList("death-loot-hint");
            _deathLootOverlay.Add(hint);

            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            scroll.contentContainer.AddToClassList("inventory-grid");
            foreach (var card in pool)
            {
                var wrapper = new VisualElement { name = "loot-card-" + card.Id.Value };
                wrapper.AddToClassList("death-loot-card");
                var row = CardRow(wrapper, card);
                var face = row.Q<Button>();
                if (face != null)
                {
                    face.RegisterCallback<PointerEnterEvent>(_ => { ShowHover(card); _hover.BringToFront(); });
                    face.RegisterCallback<PointerLeaveEvent>(_ => _hover.style.display = DisplayStyle.None);
                }
                string deckLabel = card.DeckType == CardDeckType.Door ? "Kapı" : "Hazine";
                var deckLbl = new Label(deckLabel) { enableRichText = false };
                deckLbl.AddToClassList("death-loot-deck-tag");
                wrapper.Add(deckLbl);
                var takeBtn = new Button(() => Send(MatchCommandKind.TakeDeathLoot, card.Id))
                {
                    name = "loot-take-" + card.Id.Value,
                    text = isMyTurn ? "Yağmala" : "Sıranı Bekle"
                };
                takeBtn.SetEnabled(isMyTurn);
                StyleTableButton(takeBtn, "btn_Default_Gold_Large");
                takeBtn.style.minHeight = 32;
                takeBtn.style.fontSize = 14;
                wrapper.Add(takeBtn);
                scroll.Add(wrapper);
            }
            if (pool.Length == 0)
                scroll.Add(new Label("Yağmalanacak kart kalmadı.") { enableRichText = false });
            _deathLootOverlay.Add(scroll);
            _deathLootOverlay.style.display = DisplayStyle.Flex;
            _deathLootOverlay.BringToFront();
            _hover.BringToFront();
        }

        private void OpenCurseTargetModal(VisibleCard curseCard)
        {
            if (_state == null) return;
            CardDefinition def = _definition(curseCard);
            if (def != null && (def.CardId == "db_new_edition_rules" || def.SpecialHandlerId == "curse_new_edition_rules"))
            {
                GameAudio.Play(SoundEffect.CardPlay);
                _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCurse, curseCard.Id, target: _state.View.Viewer));
                return;
            }
            OpenPlayerCurseTargetPicker(curseCard);
        }

        private void OpenGarageSaleModal(VisibleCard garageCard)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "garage-sale-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("garage_sale_title")) { enableRichText = false });

            var ownItems = _state.View.Cards
                .Where(c => c.OwnerId == _state.View.Viewer && c.Id != garageCard.Id && !c.Cursed &&
                    c.Zone is CardZone.InHand or CardZone.Equipped or CardZone.InBackpack &&
                    _definition(c)?.GoldValue.HasValue == true)
                .ToArray();

            if (ownItems.Length == 0)
            {
                page.Add(new Label(_text.Get("garage_sale_no_items")) { enableRichText = false });
                AddButton(page, "inspect_close", CloseDetail);
                _detail.Add(page);
                _detail.style.display = DisplayStyle.Flex;
                return;
            }

            page.Add(new Label(_text.Get("garage_sale_sacrifice_label")) { enableRichText = false });
            var itemNames = ownItems.Select(c =>
            {
                var d = _definition(c);
                return $"{d?.TitleTr ?? c.CardId} ({d?.GoldValue ?? 0} Altın)";
            }).ToList();
            var sacrificeDd = new DropdownField(itemNames, 0) { name = "garage-sale-sacrifice" };
            page.Add(sacrificeDd);

            var picksLabel = new Label { enableRichText = false };
            page.Add(picksLabel);

            var discardList = new ScrollView { name = "garage-sale-discard-list" };
            discardList.style.maxHeight = 260;
            page.Add(discardList);

            var selectedPicks = new List<CardInstanceId>();
            var confirmBtn = new Button { name = "garage-sale-confirm" };

            VisibleCard CurrentSacrifice() => ownItems[Math.Clamp(sacrificeDd.index, 0, ownItems.Length - 1)];

            void RefreshConfirm()
            {
                confirmBtn.text = string.Format(_text.Get("garage_sale_confirm"), selectedPicks.Count);
            }

            void RebuildDiscardList()
            {
                var sac = CurrentSacrifice();
                int maxGold = _definition(sac)?.GoldValue ?? 0;
                selectedPicks.RemoveAll(id =>
                {
                    var card = _state.View.Cards.FirstOrDefault(c => c.Id == id && c.Zone == CardZone.InDiscard);
                    return card.Id.Value == 0 || (_definition(card)?.GoldValue ?? int.MaxValue) > maxGold;
                });
                picksLabel.text = string.Format(_text.Get("garage_sale_picks_label"), maxGold);
                discardList.Clear();

                var eligible = _state.View.Cards
                    .Where(c => c.Zone == CardZone.InDiscard && c.Id != garageCard.Id && c.Id != sac.Id &&
                        _definition(c)?.GoldValue.HasValue == true &&
                        _definition(c).GoldValue.Value <= maxGold)
                    .ToArray();

                if (eligible.Length == 0)
                {
                    discardList.Add(new Label(_text.Get("garage_sale_no_discard")) { enableRichText = false });
                }
                else
                {
                    foreach (VisibleCard d in eligible)
                    {
                        var dd = _definition(d);
                        var pickId = d.Id;
                        bool chosen = selectedPicks.Contains(pickId);
                        var btn = new Button(() =>
                        {
                            GameAudio.Play(SoundEffect.UiClick);
                            if (selectedPicks.Contains(pickId)) selectedPicks.Remove(pickId);
                            else if (selectedPicks.Count < 2) selectedPicks.Add(pickId);
                            else { selectedPicks.RemoveAt(0); selectedPicks.Add(pickId); }
                            RebuildDiscardList();
                        })
                        {
                            name = "garage-pick-" + pickId.Value,
                            text = $"{(chosen ? "✓ " : "")}{dd?.TitleTr ?? d.CardId} ({dd?.GoldValue ?? 0} Altın)"
                        };
                        btn.EnableInClassList("sell-selected", chosen);
                        discardList.Add(btn);
                    }
                }
                RefreshConfirm();
            }

            sacrificeDd.RegisterValueChangedCallback(_ => RebuildDiscardList());
            confirmBtn.clicked += () =>
            {
                GameAudio.Play(SoundEffect.CardPlay);
                var sac = CurrentSacrifice();
                _commands.TrySend(new MatchCommand(MatchCommandKind.PlayGarageSale, garageCard.Id, sac.Id,
                    cards: selectedPicks.Select(id => new MatchCardSelection(id)).ToArray()));
                CloseDetail();
            };
            page.Add(confirmBtn);
            AddButton(page, "inspect_close", CloseDetail);
            RebuildDiscardList();
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenSellModal()
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "sell-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(_text.Get("sell_panel_title")) { enableRichText = false });

            var viewerSeat = _state.Seats.FirstOrDefault(s => s.Id == _state.View.Viewer);
            int viewerLevel = viewerSeat?.Level ?? 1;
            var sellable = _state.View.Cards.Where(c => c.OwnerId == _state.View.Viewer &&
                    c.Zone is CardZone.InHand or CardZone.Equipped or CardZone.InBackpack &&
                    !c.Cursed && (_definition(c)?.GoldValue ?? 0) > 0)
                .ToArray();

            if (sellable.Length == 0)
            {
                page.Add(new Label(_text.Get("sell_empty")));
                AddButton(page, "inspect_close", CloseDetail);
                _detail.Add(page);
                _detail.style.display = DisplayStyle.Flex;
                return;
            }

            var selected = new HashSet<CardInstanceId>();
            var summary = new Label(string.Format(_text.Get("sell_summary_fmt"), 0, 0)) { name = "sell-summary" };
            var warn = new Label(_text.Get("sell_level9_warn")) { name = "sell-warn" };
            warn.style.color = new Color(1f, 0.5f, 0.4f);
            warn.style.display = DisplayStyle.None;
            var confirm = new Button(() =>
            {
                GameAudio.Play(SoundEffect.Victory);
                OpenHalflingSalePicker(selected.ToArray());
            }) { name = "sell-confirm", text = _text.Get("sell_confirm") };
            confirm.SetEnabled(false);

            void Refresh()
            {
                int gold = sellable.Where(c => selected.Contains(c.Id)).Sum(c => _definition(c).GoldValue ?? 0);
                int levels = gold / 1000;
                summary.text = string.Format(_text.Get("sell_summary_fmt"), gold, levels);
                int doubled = viewerSeat?.HalflingSaleAvailable == true
                    ? gold + sellable.Where(c => selected.Contains(c.Id)).Select(c => _definition(c).GoldValue ?? 0).DefaultIfEmpty(0).Max()
                    : gold;
                bool legalNormal = levels >= 1 && viewerLevel + levels < 10;
                bool legalDouble = doubled / 1000 >= 1 && viewerLevel + doubled / 1000 < 10;
                warn.style.display = !legalNormal && !legalDouble && doubled >= 1000 ? DisplayStyle.Flex : DisplayStyle.None;
                confirm.SetEnabled(legalNormal || legalDouble);
            }

            var scroll = new ScrollView();
            foreach (VisibleCard card in sellable)
            {
                CardDefinition def = _definition(card);
                int gold = def?.GoldValue ?? 0;
                string zoneLabel = card.Zone == CardZone.InHand ? "El" : card.Zone == CardZone.Equipped ? "Kuşanılmış" : "Çanta";
                var toggle = new Toggle($"{def?.TitleTr ?? card.CardId}  ·  {gold} Altın  ({zoneLabel})") { name = "sell-toggle-" + card.Id.Value };
                toggle.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue) selected.Add(card.Id);
                    else selected.Remove(card.Id);
                    Refresh();
                });
                scroll.Add(toggle);
            }
            page.Add(scroll);
            page.Add(summary);
            page.Add(warn);
            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.Add(confirm);
            AddButton(footer, "inspect_close", CloseDetail);
            page.Add(footer);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private string CardCaption(VisibleCard card)
        {
            string owner = card.OwnerId.HasValue ? _state.Seats.FirstOrDefault(s => s.Id == card.OwnerId)?.Name + " · " : "";
            string zone = card.Zone == CardZone.InHand ? "Özel el" : card.Zone == CardZone.InBackpack ? "Çantada · Pasif" :
                card.Zone == CardZone.Equipped ? "Açık · " + (IsIdentity(_definition(card)) ? "Kimlik" : "Kuşanılmış") :
                card.Zone == CardZone.InDiscard ? "Iskarta" : "Karşılaşma";
            string annotations = (card.Cursed ? " · Lanetli Zamazingo bağlı · Bonus 0 · Gönüllü çıkarılamaz" : "") + (card.Cheated ? " · Hile bağlı" : "") +
                (card.HirelingCarried ? " · Hamal taşıyor" : "");
            if (card.AttachedToCardId.HasValue && _state?.View?.Cards != null)
            {
                VisibleCard host = _state.View.Cards.FirstOrDefault(c => c.Id == card.AttachedToCardId.Value);
                if (host.Id.Value != 0)
                    annotations += " · Bağlı olduğu eşya: " + (_definition(host)?.TitleTr ?? host.CardId);
            }
            if (_state?.View?.Cards != null)
            {
                var attachedChildren = _state.View.Cards.Where(c => c.AttachedToCardId == card.Id).ToArray();
                if (attachedChildren.Length > 0)
                    annotations += " · Bağlı kartlar: " + string.Join(", ",
                        attachedChildren.Select(c => _definition(c)?.TitleTr ?? c.CardId));
            }
            return owner + zone + annotations;
        }

        private void Inspect(VisibleCard card)
        {
            _inventoryCards = null;
            _inspected = card.Id;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            CardDefinition definition = _definition(card);

            var wrap = new VisualElement();
            wrap.AddToClassList("detail-wrap");

            var frame = new VisualElement();
            frame.AddToClassList("detail-card-frame");
            var frameTex = TableArt.CardFrame(definition);
            if (frameTex != null) frame.style.backgroundImage = new StyleBackground(frameTex);
            frame.style.paddingLeft = 24;
            frame.style.paddingRight = 24;
            frame.style.paddingTop = 24;
            frame.style.paddingBottom = 20;
            frame.style.flexDirection = FlexDirection.Column;
            frame.style.justifyContent = Justify.SpaceBetween;
            frame.style.alignItems = Align.Center;
            PopulatePhysicalCard(frame, definition, card.CardId, 24f, 16f, 15f);
            var caption = new Label(CardCaption(card)) { enableRichText = false, pickingMode = PickingMode.Ignore };
            caption.AddToClassList("detail-caption");
            frame.Add(caption);

            wrap.Add(frame);
            if (_state != null && card.OwnerId == _state.View.Viewer &&
                (_state.Phase == TurnPhase.CharacterPreparation ||
                 (_state.ActivePlayer == _state.View.Viewer &&
                  _state.Phase is TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor
                    or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate)))
            {
                var cardActions = new VisualElement();
                cardActions.style.flexDirection = FlexDirection.Row;
                cardActions.style.marginTop = 6;
                if (card.Zone == CardZone.InBackpack)
                {
                    AddButton(cardActions, "table_equip", () => { Send(MatchCommandKind.Equip, card.Id); CloseDetail(); });
                }
                else if (card.Zone == CardZone.Equipped)
                {
                    if (definition?.SpecialHandlerId == "hireling")
                        AddButton(cardActions, "table_release_hireling", () => { Send(MatchCommandKind.ReleaseHireling); CloseDetail(); });
                    else if (IsIdentity(definition))
                        AddButton(cardActions, "table_remove_identity", () => { Send(MatchCommandKind.RemoveIdentity, card.Id); CloseDetail(); });
                    else if (definition?.Category == CardCategory.Equipment)
                        AddButton(cardActions, "table_stow", () => { Send(MatchCommandKind.Stow, card.Id); CloseDetail(); });
                }
                if (cardActions.childCount > 0) wrap.Add(cardActions);
            }
            var close = AddButton(wrap, "inspect_close", CloseDetail);
            close.AddToClassList("detail-close-btn");
            _detail.Add(wrap);
            _detail.style.display = DisplayStyle.Flex;
            close.Focus();
        }

        private void InspectInventory(string title, VisibleCard[] cards)
        {
            _inventoryCards = cards;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement();
            page.AddToClassList("detail-page");
            page.AddToClassList("inventory-detail");
            page.Add(new Label(title) { enableRichText = false });
            var scroll = new ScrollView();
            scroll.contentContainer.AddToClassList("inventory-grid");
            var presentIds = new HashSet<CardInstanceId>(cards.Select(c => c.Id));
            var attachedByHost = new Dictionary<CardInstanceId, List<VisibleCard>>();
            var groupedChildIds = new HashSet<CardInstanceId>();
            foreach (VisibleCard card in cards)
            {
                if (card.AttachedToCardId.HasValue && presentIds.Contains(card.AttachedToCardId.Value) &&
                    card.AttachedToCardId.Value != card.Id)
                {
                    if (!attachedByHost.TryGetValue(card.AttachedToCardId.Value, out var children))
                    {
                        children = new List<VisibleCard>();
                        attachedByHost.Add(card.AttachedToCardId.Value, children);
                    }
                    children.Add(card);
                    groupedChildIds.Add(card.Id);
                }
            }
            foreach (VisibleCard card in cards)
            {
                if (groupedChildIds.Contains(card.Id)) continue;
                if (!attachedByHost.TryGetValue(card.Id, out var children) || children.Count == 0)
                {
                    CardRow(scroll, card);
                    continue;
                }
                var stack = new VisualElement { name = "attached-stack-" + card.Id.Value };
                stack.AddToClassList("attached-card-stack");
                var roleLabels = children.Select(GetAttachmentRoleLabel).Distinct().ToArray();
                var header = new Label("Bağlı · " + string.Join(" + ", roleLabels)) { enableRichText = false };
                header.AddToClassList("attached-stack-header");
                stack.Add(header);
                var stackCards = new VisualElement();
                stackCards.AddToClassList("attached-stack-cards");
                CardRow(stackCards, card);
                foreach (VisibleCard child in children)
                {
                    var childRow = CardRow(stackCards, child);
                    childRow.AddToClassList("attached-child-card");
                }
                stack.Add(stackCards);
                scroll.Add(stack);
            }
            if (cards.Length == 0)
            {
                var emptyLbl = new Label("Bu alanda açık kart yok.");
                emptyLbl.AddToClassList("inventory-empty-label");
                scroll.Add(emptyLbl);
            }
            page.Add(scroll);
            var close = AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
            close.Focus();
        }

        private string GetAttachmentRoleLabel(VisibleCard card)
        {
            CardDefinition def = _definition(card);
            if (def?.Category == CardCategory.ItemEnhancer) return "Eşya Geliştirici";
            if (def?.SpecialHandlerId == "cheat_attach_to_item") return "Hile!";
            if (def?.SpecialHandlerId == "hireling") return "Hamal";
            return "Bağlı Kart";
        }

        private void CloseDetail()
        {
            _detail.style.display = DisplayStyle.None;
            _detail.Clear();
            _inspected = null;
            _inventoryCards = null;
            _shownExtraSplitRevision = 0;
            _shownThiefRollRevision = 0;
            _shownOrcCurseRevision = 0;
        }

        private void AddInlineSellControls(ClientMatchState state)
        {
            if (_sellSelection.Count == 0) return;
            var viewerSeat = state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer);
            int viewerLevel = viewerSeat?.Level ?? 1;
            int totalGold = state.View.Cards
                .Where(c => _sellSelection.Contains(c.Id) && c.OwnerId == state.View.Viewer)
                .Sum(c => _definition(c)?.GoldValue ?? 0);
            int levels = totalGold / 1000;
            bool hitsCap = levels >= 1 && viewerLevel + levels >= 10;

            var confirm = new Button(() =>
            {
                GameAudio.Play(SoundEffect.Victory);
                OpenHalflingSalePicker(_sellSelection.ToArray());
                _sellSelection.Clear();
                _fingerprint = null;
            })
            {
                name = "sell-confirm",
                text = string.Format(_text.Get("sell_confirm_fmt"), totalGold, levels)
            };
            int doubledGold = viewerSeat?.HalflingSaleAvailable == true
                ? totalGold + state.View.Cards.Where(c => _sellSelection.Contains(c.Id)).Select(c => _definition(c)?.GoldValue ?? 0).DefaultIfEmpty(0).Max()
                : totalGold;
            bool legalDouble = doubledGold / 1000 >= 1 && viewerLevel + doubledGold / 1000 < 10;
            confirm.SetEnabled((levels >= 1 && !hitsCap) || legalDouble);
            if (hitsCap && !legalDouble) confirm.tooltip = _text.Get("sell_level9_warn");
            _actions.Add(confirm);

            _actions.Add(new Button(() =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                _sellSelection.Clear();
                _fingerprint = null;
                Render(_state);
            }) { name = "sell-cancel", text = _text.Get("sell_cancel") });
        }

        private void AddPile(PublicPileState pile)
        {
            string key = pile.Kind == CardDeckType.Door ? "door" : "treasure";
            var pair = new VisualElement { name = key + "-pair" };
            pair.AddToClassList("pile-pair");
            pair.AddToClassList(key + "-pair");
            bool ownTurn = _state != null && _state.ActivePlayer == _state.View.Viewer;
            bool canKick = ownTurn && _state.Phase == TurnPhase.StartOfTurnPrep;
            bool canLoot = ownTurn && _state.Phase == TurnPhase.LookForTroubleOrLootTheRoom;
            foreach (bool discard in new[] { false, true })
            {
                var slot = new VisualElement { name = key + (discard ? "-discard" : "-deck") };
                slot.AddToClassList("pile-slot");
                slot.EnableInClassList("treasure-pile", pile.Kind == CardDeckType.Treasure);
                if (discard)
                {
                    slot.AddToClassList("discard-pile-slot");
                    slot.Add(new Label(_text.Get("pile_discard_short")));
                }
                else
                    slot.AddToClassList("closed-deck-slot");
                if (discard && pile.TopDiscard.HasValue)
                {
                    var card = CardRow(slot, pile.TopDiscard.Value);
                    card.AddToClassList("pile-card");
                }
                else
                {
                    var back = discard ? TableArt.Pile(pile.Kind, true) : TableArt.CardBack(pile.Kind);
                    back.AddToClassList("pile-back");
                    back.AddToClassList(discard ? "discard-placeholder" : "closed-deck-back");
                    if (!discard && pile.Kind == CardDeckType.Door && (canKick || canLoot))
                    {
                        slot.AddToClassList("clickable-deck");
                        var deckBtn = new Button(() => Send(canKick ? MatchCommandKind.KickDoor : MatchCommandKind.LootRoom))
                        {
                            name = canKick ? "kick_door" : "loot_room",
                            tooltip = _text.Get(canKick ? "door_click_hint" : "door_loot_hint")
                        };
                        deckBtn.AddToClassList("pile-deck-btn");
                        deckBtn.Add(back);
                        slot.Add(deckBtn);
                    }
                    else
                    {
                        slot.Add(back);
                    }
                }
                if (discard && pile.Discarded > 0)
                {
                    var kind = pile.Kind;
                    var browseBtn = new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.UiClick);
                        var allDiscards = _state.View.Cards
                            .Where(c => c.Zone == CardZone.InDiscard && c.DeckType == kind)
                            .ToArray();
                        string title = (kind == CardDeckType.Door ? "Kapı" : "Hazine") + " Iskarta · " + allDiscards.Length + " (En Üst → En Alt)";
                        InspectInventory(title, allDiscards);
                    })
                    {
                        name = key + "-discard-browse",
                        text = pile.Discarded + " kart",
                        tooltip = "Tüm ıskarta kartlarını tam boyutta gör"
                    };
                    browseBtn.AddToClassList("pile-browse-btn");
                    slot.Add(browseBtn);
                }
                else
                {
                    slot.Add(new Label((discard ? pile.Discarded : pile.Remaining) + " kart"));
                }
                pair.Add(slot);
            }
            _piles.Add(pair);
        }

        private void AnimateChanges(ClientMatchState state)
        {
            foreach (CardMovementState move in state.Movements.Where(move => move.Sequence > _lastMovement))
            {
                string source = ElementFor(move.From, move.PreviousOwner, move.Kind);
                string destination = ElementFor(move.To, move.NewOwner, move.Kind);
                if (source != destination)
                    AnimateCard(move.Face ?? default, source, destination, !move.Face.HasValue, move.Kind);
                _lastMovement = move.Sequence;
            }
        }

        private string ElementFor(CardZone zone, PlayerId? owner, CardDeckType kind)
        {
            if (zone == CardZone.InDeck) return kind == CardDeckType.Door ? "door-deck" : "treasure-deck";
            if (zone == CardZone.InDiscard) return kind == CardDeckType.Door ? "door-discard" : "treasure-discard";
            if (zone == CardZone.InHand) return owner == _state.View.Viewer ? "hand" : "rack-" + owner?.Value;
            if (zone is CardZone.Equipped or CardZone.InBackpack) return "rack-" + owner?.Value;
            return "public-cards";
        }

        private void AnimateCard(VisibleCard card, string source, string destination, bool hidden, CardDeckType kind)
        {
            var image = hidden ? TableArt.CardBack(kind) : TableArt.Card(_definition(card)?.ArtAssetId, 6);
            image.AddToClassList("moving-card");
            if (GameSettings.FastAnimations)
                image.style.transitionDuration = new List<TimeValue> { new TimeValue(0.12f, TimeUnit.Second) };
            image.style.opacity = 0;
            _motion.Add(image);
            _motion.schedule.Execute(() =>
            {
                var from = _mount.Q(source);
                var to = _mount.Q(destination);
                if (from == null || to == null || image.parent == null) { image.RemoveFromHierarchy(); return; }
                Vector2 start = _motion.WorldToLocal(from.worldBound.center);
                Vector2 end = _motion.WorldToLocal(to.worldBound.center);
                image.style.left = start.x - 34;
                image.style.top = start.y - 55;
                image.style.opacity = 1;
                image.schedule.Execute(() => image.style.translate = new Translate(end.x - start.x, end.y - start.y)).StartingIn(20);
                image.schedule.Execute(() => image.RemoveFromHierarchy()).StartingIn(470);
            }).StartingIn(25);
        }

        private static readonly (ActiveCurseFlags Flag, string Id, string LabelKey, string DescKey)[] CurseBadgeDescriptors =
        {
            (ActiveCurseFlags.ChickenOnHead, "chicken", "curse_badge_chicken", "curse_desc_chicken"),
            (ActiveCurseFlags.MalignMirror, "malign_mirror", "curse_badge_malign_mirror", "curse_desc_malign_mirror"),
            (ActiveCurseFlags.NoHelper, "no_helper", "curse_badge_no_helper", "curse_desc_no_helper"),
            (ActiveCurseFlags.NoFootwear, "no_footwear", "curse_badge_no_footwear", "curse_desc_no_footwear"),
            (ActiveCurseFlags.NoTreasure, "no_treasure", "curse_badge_no_treasure", "curse_desc_no_treasure"),
            (ActiveCurseFlags.Necrophobia, "necrophobia", "curse_badge_necrophobia", "curse_desc_necrophobia"),
            (ActiveCurseFlags.TinyHands, "tiny_hands", "curse_badge_tiny_hands", "curse_desc_tiny_hands"),
            (ActiveCurseFlags.GenderPenalty, "gender_penalty", "curse_badge_gender_penalty", "curse_desc_gender_penalty"),
            (ActiveCurseFlags.NoHandItemsNextCombat, "no_hand_items", "curse_badge_no_hand_items", "curse_desc_no_hand_items")
        };

        private void OpenCurseDetailModal(string seatName, string badgeLabel, string description)
        {
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "active-curse-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label(string.Format(_text.Get("seat_curses_modal_title"), seatName)) { enableRichText = false });
            page.Add(new Label(badgeLabel) { enableRichText = false });
            page.Add(new Label(description) { enableRichText = false });
            AddButton(page, "inspect_close", () => { _detail.Clear(); _detail.style.display = DisplayStyle.None; });
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void PlayIdentityFromHand(VisibleCard card, CardDefinition def, ClientMatchState state)
        {
            if (def != null && def.Category is CardCategory.Race or CardCategory.Class)
            {
                string modifier = def.Category == CardCategory.Race ? "half_breed" : "super_munchkin";
                bool hasModifier = state.View.Cards.Any(c =>
                    c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                    _definition(c)?.SpecialHandlerId == modifier);
                var sameCat = state.View.Cards.Where(c =>
                    c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                    _definition(c)?.Category == def.Category).ToArray();
                if (!hasModifier && sameCat.Length == 1 &&
                    _definition(sameCat[0])?.SpecialHandlerId != def.SpecialHandlerId)
                {
                    GameAudio.Play(SoundEffect.Equip);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlayIdentity, card.Id, otherCard: sameCat[0].Id));
                    return;
                }
            }
            Send(MatchCommandKind.PlayIdentity, card.Id);
        }

        private void AddRecipient(VisualElement row, VisibleCard card, ClientMatchState state)
        {
            var living = state.Seats.Where(s => !s.Dead).ToArray();
            int minimum = living.Min(s => s.Level);
            var labels = new List<string> { _text.Get("table_keep") };
            var destinations = new List<PlayerId?> { null };
            foreach (var seat in living.Where(s => s.Level == minimum))
            {
                labels.Add(seat.Id == state.View.Viewer ? _text.Get("table_discard") :
                    string.Format(_text.Get("table_give"), seat.Id.Value, seat.Name));
                destinations.Add(seat.Id == state.View.Viewer ? (PlayerId?)null : seat.Id);
            }
            int index = _distribution.TryGetValue(card.Id, out var choice)
                ? destinations.FindIndex(1, p => p == choice.Recipient) : 0;
            if (index < 0)
            {
                _distribution.Remove(card.Id);
                index = 0;
            }
            var field = new DropdownField(labels, index) { name = "recipient-" + card.Id.Value };
            field.RegisterValueChangedCallback(evt =>
            {
                int selected = labels.IndexOf(evt.newValue);
                if (selected <= 0)
                    _distribution.Remove(card.Id);
                else
                    _distribution[card.Id] = new MatchCardSelection(card.Id, destinations[selected]);
                UpdateChoiceCount();
            });
            row.Add(field);

            var def = _definition(card);
            if (IsSupportedCurseDef(def) || IsIdentity(def))
            {
                var actions = new VisualElement();
                actions.AddToClassList("fan-card-actions");
                actions.AddToClassList("charity-card-actions");
                if (IsSupportedCurseDef(def))
                    AddButton(actions, "table_play_curse", () => OpenCurseTargetModal(card));
                if (IsIdentity(def))
                    AddButton(actions, "table_charity_equip_identity", () => PlayIdentityFromHand(card, def, state));
                row.Add(actions);
            }
        }

        private int ComputePostActionExcess(ClientMatchState state, VisibleCard[] ownHand)
        {
            if (state == null || ownHand == null) return 0;
            bool isDwarf = state.View.Cards.Any(c =>
                c.OwnerId == state.View.Viewer && c.Zone == CardZone.Equipped &&
                _definition(c)?.SpecialHandlerId == "race_dwarf");
            return Math.Max(0, ownHand.Length - (isDwarf ? 6 : 5));
        }

        private int CurrentCharityRequiredCount(ClientMatchState state)
        {
            if (state == null) return 0;
            if (state.CharityExcess > 0) return state.CharityExcess;
            if (state.Phase == TurnPhase.PostActionAndTradeGate && state.ActivePlayer == state.View.Viewer)
            {
                var ownHand = state.View.Cards.Where(c => c.Zone == CardZone.InHand && c.OwnerId == state.View.Viewer).ToArray();
                return ComputePostActionExcess(state, ownHand);
            }
            return 0;
        }

        private void UpdateChoiceCount()
        {
            int required = CurrentCharityRequiredCount(_state);
            _count.text = string.Format(_text.Get("table_distribution"), _distribution.Count, required);
            _confirm?.SetEnabled(_distribution.Count == required && required > 0);
        }

        private void SendCombatCard(CardInstanceId card, int side)
        {
            GameAudio.Play(side == 1 ? SoundEffect.CombatStart : SoundEffect.Equip);
            _commands.TrySend(new MatchCommand(MatchCommandKind.PlayCombatCard, card, value: side));
        }

        private void Send(MatchCommandKind kind, CardInstanceId card = default)
        {
            switch (kind)
            {
                case MatchCommandKind.KickDoor:
                    GameAudio.Play(SoundEffect.DoorKick);
                    break;
                case MatchCommandKind.Equip:
                case MatchCommandKind.SwapEquipment:
                case MatchCommandKind.Stow:
                case MatchCommandKind.PlayIdentity:
                    GameAudio.Play(SoundEffect.Equip);
                    break;
                case MatchCommandKind.ClaimCombatVictory:
                    GameAudio.Play(SoundEffect.Victory);
                    break;
                case MatchCommandKind.RunAway:
                    GameAudio.Play(SoundEffect.EscapeDice);
                    break;
                default:
                    GameAudio.Play(SoundEffect.CardPlay);
                    break;
            }
            _commands.TrySend(new MatchCommand(kind, card));
        }

        private void Action(string key, MatchCommandKind kind) => AddButton(_actions, key, () => Send(kind));

        private void AttachCornerTorches(VisualElement surface)
        {
            var glowTex = TableArt.MenuTexture("TorchBackGlow");
            var flameTex = TableArt.MenuTexture("TorchFlame");
            if (glowTex == null || flameTex == null) return;

            var glows = new VisualElement[2];
            var flames = new VisualElement[2];
            float[] leftPct = { 1.2f, 92.5f };
            for (int i = 0; i < 2; i++)
            {
                var glow = new VisualElement { pickingMode = PickingMode.Ignore };
                glow.AddToClassList("table-torch-glow");
                glow.style.backgroundImage = new StyleBackground(glowTex);
                glow.style.left = Length.Percent(leftPct[i] - 3.0f);
                glow.style.top = Length.Percent(-1.0f);
                surface.Add(glow);
                glows[i] = glow;
            }
            int tick = 0;
            _torchAnim = surface.schedule.Execute(() =>
            {
                tick++;
                float wave = Mathf.Sin(tick * 0.45f) * 0.08f + Mathf.Sin(tick * 0.9f) * 0.04f;
                for (int i = 0; i < 2; i++)
                {
                    float offset = i == 0 ? wave : -wave;
                    glows[i].style.opacity = Mathf.Clamp01(0.32f + offset * 0.9f);
                }
            }).Every(110);
        }

        private static void StyleTableButton(Button btn, string texName, bool lightText = false)
        {
            btn.AddToClassList("munchkin-table-btn");
            if (lightText) btn.AddToClassList("munchkin-table-btn-light");
            var bg = TableArt.MenuTexture(texName);
            if (bg != null) btn.style.backgroundImage = new StyleBackground(bg);
            if (TableArt.TitleFont != null) btn.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
        }

        private Button AddButton(VisualElement parent, string key, Action clicked)
        {
            var button = new Button(clicked) { name = key, text = _text.Get(key) };
            bool isDanger = key.Contains("close") || key.Contains("cancel") || key.Contains("escape") ||
                            key.Contains("curse") || key.Contains("remove") || key.Contains("leave");
            bool isPositive = key.Contains("kick") || key.Contains("victory") || key.Contains("confirm") ||
                              key.Contains("loot") || key.Contains("equip") || key.Contains("accept");
            if (isDanger) StyleTableButton(button, "btn_Default_Red", lightText: true);
            else if (isPositive) StyleTableButton(button, "btn_Default_Green_Large", lightText: true);
            else StyleTableButton(button, "btn_Default_Gold_Large", lightText: false);
            parent.Add(button);
            return button;
        }

        private void OpenSettings()
        {
            _settingsHost.Clear();
            _settingsHost.Add(SettingsModal.Build(_text, CloseSettings));
            _settingsHost.style.display = DisplayStyle.Flex;
        }

        private void CloseSettings()
        {
            _settingsHost.Clear();
            _settingsHost.style.display = DisplayStyle.None;
        }

        public void Reset()
        {
            ResetLiveTradeUi();
            ResetClericRewardUi();
            ResetOrcCurseUi();
            ResetExtraUi();
            ResetDeckDecisions();
            CloseDetail();
            CloseSettings();
            _state = null;
            _distribution.Clear();
            _sellSelection.Clear();
            _menuPopup.style.display = DisplayStyle.None;
            _hand.Clear();
            _publicCards.Clear();
            _piles.Clear();
            _motion.Clear();
            _combatArena.Clear();
            _combatArena.style.display = DisplayStyle.None;
            _hover.style.display = DisplayStyle.None;
            _fingerprint = null;
            _lastMovement = 0;
            _seats.Clear();
            _actions.Clear();
            // Ensure any dynamically added action buttons get Munchkin styling right after render.
            _actions.schedule.Execute(() =>
            {
                foreach (var child in _actions.Children())
                {
                    if (child is Button b && !b.ClassListContains("munchkin-table-btn"))
                        StyleTableButton(b, "btn_Default_Gold_Large", lightText: false);
                }
            });
            _confirm = null;
        }

        public void Dispose()
        {
            ResetLiveTradeUi();
            ResetClericRewardUi();
            ResetOrcCurseUi();
            ResetExtraUi();
            ResetDeckDecisions();
            _torchAnim?.Pause();
            _torchAnim = null;
            _diceAnim?.Pause();
            _diceAnim = null;
            GameSettings.Changed -= OnSettingsChanged;
            _resizeRender?.Pause();
            _resizeRender = null;
            _mount.UnregisterCallback<GeometryChangedEvent>(OnTableGeometryChanged);
            _subscription.Dispose();
            _mount.Clear();
        }
    }
}
