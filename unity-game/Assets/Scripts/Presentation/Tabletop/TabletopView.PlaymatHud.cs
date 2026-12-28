using System;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Artwork;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Tabletop
{
    public sealed partial class TabletopView
    {
        private VisualElement _phaseRibbon;
        private VisualElement _passBellWrap;
        private Button _passBellBtn;
        private Label _passBellCaption;
        private Action _passBellAction;

        private static readonly (string Id, string LabelTr)[] PhaseRibbonSteps =
        {
            ("phase-step-prep", "1. Hazırlık"),
            ("phase-step-kick", "2. Kapıyı Tekmele"),
            ("phase-step-loot", "3. Odayı Yağmala"),
            ("phase-step-charity", "4. Hayırseverlik"),
            ("phase-step-end", "5. Tur Sonu")
        };

        private void InitPlaymatHud(VisualElement mount)
        {
            _phaseRibbon = mount.Q("phase-ribbon");
            if (_phaseRibbon != null)
            {
                _phaseRibbon.Clear();
                for (int i = 0; i < PhaseRibbonSteps.Length; i++)
                {
                    if (i > 0)
                    {
                        var sep = new Label("▸") { pickingMode = PickingMode.Ignore };
                        sep.AddToClassList("phase-step-sep");
                        _phaseRibbon.Add(sep);
                    }
                    var pill = new Label(PhaseRibbonSteps[i].LabelTr)
                    {
                        name = PhaseRibbonSteps[i].Id,
                        pickingMode = PickingMode.Ignore,
                        enableRichText = false
                    };
                    pill.AddToClassList("phase-step");
                    if (TableArt.TitleFont != null)
                        pill.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                    _phaseRibbon.Add(pill);
                }
            }

            _passBellWrap = mount.Q("pass-bell-wrap");
            if (_passBellWrap != null)
            {
                _passBellWrap.Clear();
                _passBellBtn = new Button(() => _passBellAction?.Invoke())
                {
                    name = "pass-bell-btn"
                };
                _passBellBtn.AddToClassList("pass-bell-btn");
                var bellTex = TableArt.CombatTexture("DismissalBell_01");
                if (bellTex != null)
                {
                    var bellImg = new Image
                    {
                        image = bellTex,
                        scaleMode = ScaleMode.ScaleToFit,
                        pickingMode = PickingMode.Ignore
                    };
                    bellImg.AddToClassList("pass-bell-icon");
                    _passBellBtn.Add(bellImg);
                }
                _passBellCaption = new Label("Pas Zili")
                {
                    name = "pass-bell-caption",
                    pickingMode = PickingMode.Ignore,
                    enableRichText = false
                };
                _passBellCaption.AddToClassList("pass-bell-caption");
                if (TableArt.TitleFont != null)
                    _passBellCaption.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                _passBellBtn.Add(_passBellCaption);
                _passBellWrap.Add(_passBellBtn);
                _passBellWrap.style.display = DisplayStyle.None;
            }
        }

        private void UpdatePhaseRibbon(ClientMatchState state, int postActionExcess)
        {
            if (_phaseRibbon == null || state == null) return;
            string activeStepId = ResolveActivePhaseStepId(state.Phase, state.CharityExcess > 0 || postActionExcess > 0);
            foreach (var step in PhaseRibbonSteps)
            {
                var el = _phaseRibbon.Q(step.Id);
                el?.EnableInClassList("phase-step-active", step.Id == activeStepId);
            }
        }

        private static string ResolveActivePhaseStepId(TurnPhase phase, bool hasCharityWork) => phase switch
        {
            TurnPhase.CharacterPreparation => "phase-step-prep",
            TurnPhase.StartOfTurnPrep => "phase-step-prep",
            TurnPhase.KickOpenTheDoor => "phase-step-kick",
            TurnPhase.CombatSubflow => "phase-step-kick",
            TurnPhase.DeathLooting => "phase-step-kick",
            TurnPhase.LookForTroubleOrLootTheRoom => "phase-step-loot",
            TurnPhase.Charity => "phase-step-charity",
            TurnPhase.PostActionAndTradeGate => hasCharityWork ? "phase-step-charity" : "phase-step-end",
            TurnPhase.TurnEndAutosave => "phase-step-end",
            _ => "phase-step-prep"
        };

        private void UpdatePassBell(ClientMatchState state, bool ownTurn, int postActionExcess)
        {
            if (_passBellWrap == null || _passBellBtn == null || state == null)
            {
                if (_passBellWrap != null) _passBellWrap.style.display = DisplayStyle.None;
                return;
            }

            _passBellAction = null;
            bool viewerDead = state.Seats.FirstOrDefault(s => s.Id == state.View.Viewer)?.Dead ?? true;

            if (!viewerDead &&
                state.Phase == TurnPhase.CombatSubflow &&
                state.Combat?.Stage is CombatStage.VictoryWindow or CombatStage.EscapeWindow &&
                state.Combat.Owner != state.View.Viewer &&
                state.Combat.Helper != state.View.Viewer)
            {
                int mySeatIdx = -1;
                for (int si = 0; si < state.Seats.Count; si++)
                {
                    if (state.Seats[si].Id == state.View.Viewer) { mySeatIdx = si; break; }
                }
                if (mySeatIdx >= 0 && !state.Combat.HasPassedVictory(mySeatIdx))
                {
                    _passBellCaption.text = "Pas Zili";
                    _passBellBtn.tooltip = _text.Get("combat_continue");
                    _passBellAction = () =>
                    {
                        GameAudio.Play(SoundEffect.UiClick);
                        _commands.TrySend(new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 0));
                    };
                    _passBellWrap.style.display = DisplayStyle.Flex;
                    return;
                }
            }

            if (ownTurn &&
                state.Phase == TurnPhase.PostActionAndTradeGate &&
                postActionExcess == 0 &&
                state.CharityExcess == 0)
            {
                _passBellCaption.text = "Turu Bitir";
                _passBellBtn.tooltip = _text.Get("end_turn");
                _passBellAction = () => Send(MatchCommandKind.EndTurn);
                _passBellWrap.style.display = DisplayStyle.Flex;
                return;
            }

            _passBellWrap.style.display = DisplayStyle.None;
        }

        private void BuildPlaymatPile(PublicPileState pile)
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
                    var discardHeading = new Label(_text.Get("pile_discard_short")) { pickingMode = PickingMode.Ignore };
                    discardHeading.AddToClassList("pile-zone-caption");
                    slot.Add(discardHeading);
                }
                else
                {
                    slot.AddToClassList("closed-deck-slot");
                    var deckHeading = new Label(pile.Kind == CardDeckType.Door ? "KAPI" : "HAZİNE") { pickingMode = PickingMode.Ignore };
                    deckHeading.AddToClassList("pile-zone-caption");
                    slot.Add(deckHeading);
                }

                if (discard && pile.TopDiscard.HasValue)
                {
                    var card = CardRow(slot, pile.TopDiscard.Value);
                    card.AddToClassList("pile-card");
                }
                else if (!discard)
                {
                    var stackWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                    stackWrap.AddToClassList("deck-stack-wrap");

                    int slabs = pile.Remaining <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(pile.Remaining / 18f), 1, 5);
                    for (int s = slabs; s >= 1; s--)
                    {
                        var slab = new VisualElement { pickingMode = PickingMode.Ignore };
                        slab.AddToClassList("deck-stack-slab");
                        slab.style.translate = new Translate(s * 1.6f, s * 2.1f);
                        if (pile.Kind == CardDeckType.Treasure)
                            slab.style.backgroundColor = new Color(0.36f, 0.25f, 0.08f, 0.96f);
                        stackWrap.Add(slab);
                    }

                    var back = TableArt.CardBack(pile.Kind);
                    back.AddToClassList("pile-back");
                    back.AddToClassList("closed-deck-back");
                    if (pile.Remaining <= 0) back.style.opacity = 0.28f;

                    if (pile.Kind == CardDeckType.Door && (canKick || canLoot))
                    {
                        slot.AddToClassList("clickable-deck");
                        stackWrap.pickingMode = PickingMode.Position;
                        var deckBtn = new Button(() => Send(canKick ? MatchCommandKind.KickDoor : MatchCommandKind.LootRoom))
                        {
                            name = canKick ? "kick_door" : "loot_room",
                            tooltip = _text.Get(canKick ? "door_click_hint" : "door_loot_hint")
                        };
                        deckBtn.AddToClassList("pile-deck-btn");
                        deckBtn.Add(back);
                        stackWrap.Add(deckBtn);
                    }
                    else
                    {
                        stackWrap.Add(back);
                    }

                    slot.Add(stackWrap);
                }
                else
                {
                    var back = TableArt.Pile(pile.Kind, true);
                    back.AddToClassList("pile-back");
                    back.AddToClassList("discard-placeholder");
                    slot.Add(back);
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

        private void ResetPlaymatHud()
        {
            _passBellAction = null;
            if (_passBellWrap != null) _passBellWrap.style.display = DisplayStyle.None;
            if (_phaseRibbon != null)
            {
                foreach (var step in PhaseRibbonSteps)
                    _phaseRibbon.Q(step.Id)?.RemoveFromClassList("phase-step-active");
            }
        }
    }
}
