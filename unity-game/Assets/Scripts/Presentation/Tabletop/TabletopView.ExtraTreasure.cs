using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Artwork;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Tabletop
{
    public sealed partial class TabletopView
    {
        private VisualElement _actionLogPanel;
        private ScrollView _actionLogScroll;
        private bool _actionLogExpanded;
        private int _actionLogCount;
        private Label _actionLogTitle;
        private string _lastLoggedActionNotice = string.Empty;
        private string _lastLoggedCombatNotice = string.Empty;
        private string _lastLoggedTurnPhase = string.Empty;

        private int _shownExtraSplitRevision;
        private int _extraSplitDraftHelper;
        private int _shownThiefRollRevision;

        private void ResetExtraUi()
        {
            _shownExtraSplitRevision = 0;
            _shownThiefRollRevision = 0;
            if (_detail.Q("extra-treasure-split-modal") != null ||
                _detail.Q("thief-roll-modal") != null ||
                _detail.Q("kneepads-picker-modal") != null)
                CloseDetail();
        }

        private void EnsureActionLogPanel()
        {
            if (_actionLogPanel != null) return;
            _actionLogPanel = new VisualElement { name = "action-log-panel" };
            _actionLogPanel.style.position = Position.Absolute;
            _actionLogPanel.style.right = 14;
            _actionLogPanel.style.bottom = 16;
            _actionLogPanel.style.width = 276;
            _actionLogPanel.style.maxHeight = 172;
            _actionLogPanel.style.backgroundColor = new Color(0.06f, 0.04f, 0.03f, 0.86f);
            _actionLogPanel.style.borderTopWidth = 2;
            _actionLogPanel.style.borderBottomWidth = 2;
            _actionLogPanel.style.borderLeftWidth = 2;
            _actionLogPanel.style.borderRightWidth = 2;
            var border = new Color(0.72f, 0.54f, 0.26f, 0.92f);
            _actionLogPanel.style.borderTopColor = border;
            _actionLogPanel.style.borderBottomColor = border;
            _actionLogPanel.style.borderLeftColor = border;
            _actionLogPanel.style.borderRightColor = border;
            _actionLogPanel.style.borderTopLeftRadius = 8;
            _actionLogPanel.style.borderTopRightRadius = 8;
            _actionLogPanel.style.borderBottomLeftRadius = 8;
            _actionLogPanel.style.borderBottomRightRadius = 8;
            _actionLogPanel.style.paddingLeft = 8;
            _actionLogPanel.style.paddingRight = 8;
            _actionLogPanel.style.paddingTop = 5;
            _actionLogPanel.style.paddingBottom = 5;

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            _actionLogTitle = new Label("Günlük (0)") { enableRichText = false };
            _actionLogTitle.style.color = new Color(1f, 0.88f, 0.55f);
            _actionLogTitle.style.fontSize = 12;
            header.Add(_actionLogTitle);

            var toggleBtn = new Button(() =>
            {
                _actionLogExpanded = !_actionLogExpanded;
                if (_actionLogScroll != null)
                    _actionLogScroll.style.display = _actionLogExpanded ? DisplayStyle.Flex : DisplayStyle.None;
            }) { name = "action-log-toggle", text = "Aç / Gizle" };
            toggleBtn.style.fontSize = 10;
            toggleBtn.style.paddingLeft = 6;
            toggleBtn.style.paddingRight = 6;
            toggleBtn.style.height = 20;
            header.Add(toggleBtn);
            _actionLogPanel.Add(header);

            _actionLogScroll = new ScrollView { name = "action-log-scroll" };
            _actionLogScroll.style.maxHeight = 132;
            _actionLogScroll.style.marginTop = 4;
            _actionLogScroll.style.display = _actionLogExpanded ? DisplayStyle.Flex : DisplayStyle.None;
            _actionLogPanel.Add(_actionLogScroll);
            _mount.Add(_actionLogPanel);
        }

        private void AppendActionLog(string message, Color color)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            EnsureActionLogPanel();
            var lbl = new Label("• " + message) { enableRichText = false };
            lbl.style.fontSize = 11;
            lbl.style.color = color;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.marginBottom = 2;
            _actionLogScroll.Add(lbl);
            _actionLogCount++;
            if (_actionLogTitle != null)
                _actionLogTitle.text = $"Günlük ({Math.Min(_actionLogCount, 40)})";
            while (_actionLogScroll.contentContainer.childCount > 40)
                _actionLogScroll.RemoveAt(0);
            _actionLogScroll.schedule.Execute(() =>
            {
                if (_actionLogScroll != null && _actionLogScroll.contentContainer.childCount > 0)
                    _actionLogScroll.ScrollTo(_actionLogScroll.contentContainer[_actionLogScroll.contentContainer.childCount - 1]);
            });
        }

        private void UpdateActionLog(ClientMatchState state)
        {
            if (state == null || state.TurnNumber == 0) return;
            EnsureActionLogPanel();
            string activeName = state.Seats.FirstOrDefault(s => s.Id == state.ActivePlayer)?.Name ?? "";
            string phaseKey = state.TurnNumber + ":" + state.Phase + ":" + activeName;
            if (phaseKey != _lastLoggedTurnPhase)
            {
                _lastLoggedTurnPhase = phaseKey;
                string phaseLabel = _text.Get("phase_" + state.Phase.ToString().ToLowerInvariant());
                AppendActionLog($"Tur {state.TurnNumber} ({activeName}) — {phaseLabel}", new Color(0.95f, 0.85f, 0.55f));
            }
            if (!string.IsNullOrWhiteSpace(state.Notice) && state.Notice != _lastLoggedActionNotice)
            {
                _lastLoggedActionNotice = state.Notice;
                AppendActionLog(state.Notice, new Color(0.92f, 0.94f, 0.96f));
            }
            string cNotice = state.Combat?.Notice ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(cNotice) && cNotice != _lastLoggedCombatNotice)
            {
                _lastLoggedCombatNotice = cNotice;
                AppendActionLog(cNotice, new Color(1f, 0.78f, 0.55f));
            }
        }

        private void UpdateExtraTreasureUi(ClientMatchState state)
        {
            var split = state.PendingExtraSplit;
            if (split == null)
            {
                if (_shownExtraSplitRevision != 0 && _detail.Q("extra-treasure-split-modal") != null) CloseDetail();
                _shownExtraSplitRevision = 0;
                return;
            }
            if (_shownExtraSplitRevision == split.Revision && _detail.Q("extra-treasure-split-modal") != null) return;
            _shownExtraSplitRevision = split.Revision;
            _extraSplitDraftHelper = Math.Clamp(split.ProposedHelperExtra, 0, split.ExtraTreasures);

            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();

            var page = new VisualElement { name = "extra-treasure-split-modal" };
            page.AddToClassList("detail-page");
            string ownerName = state.Seats.FirstOrDefault(s => s.Id == split.Owner)?.Name ?? "Savaşçı";
            string helperName = state.Seats.FirstOrDefault(s => s.Id == split.Helper)?.Name ?? "Yardımcı";
            int total = split.BaseOwnerShare + split.BaseHelperShare + split.ExtraTreasures;

            page.Add(new Label("İlave Hazine Paylaşımı") { enableRichText = false });
            page.Add(new Label($"İlk anlaşma: {ownerName} {split.BaseOwnerShare} · {helperName} {split.BaseHelperShare}") { enableRichText = false });
            page.Add(new Label($"+{split.ExtraTreasures} İlave Hazine (Toplam {total})") { enableRichText = false });
            page.Add(new Label($"Güncel teklif: {ownerName} +{split.ExtraTreasures - split.ProposedHelperExtra} · {helperName} +{split.ProposedHelperExtra}") { enableRichText = false });
            page.Add(new Label($"Onay: {ownerName} {(split.OwnerAccepted ? "✓" : "…")} · {helperName} {(split.HelperAccepted ? "✓" : "…")}") { enableRichText = false });

            bool isParty = state.View.Viewer == split.Owner || state.View.Viewer == split.Helper;
            if (!isParty)
            {
                page.Add(new Label($"{ownerName} ve {helperName} ilave hazineyi paylaşıyor...") { enableRichText = false });
            }
            else
            {
                var pickerRow = new VisualElement();
                pickerRow.style.flexDirection = FlexDirection.Row;
                pickerRow.style.alignItems = Align.Center;
                pickerRow.style.marginTop = 8;
                var previewLbl = new Label($"{ownerName}: +{split.ExtraTreasures - _extraSplitDraftHelper} · {helperName}: +{_extraSplitDraftHelper}")
                { enableRichText = false };
                void RefreshPreview() => previewLbl.text =
                    $"{ownerName}: +{split.ExtraTreasures - _extraSplitDraftHelper} · {helperName}: +{_extraSplitDraftHelper}";
                var minusBtn = new Button(() => { _extraSplitDraftHelper = Math.Max(0, _extraSplitDraftHelper - 1); RefreshPreview(); }) { text = "−" };
                var plusBtn = new Button(() => { _extraSplitDraftHelper = Math.Min(split.ExtraTreasures, _extraSplitDraftHelper + 1); RefreshPreview(); }) { text = "+" };
                StyleTableButton(minusBtn, "btn_Default_Gold_Large");
                StyleTableButton(plusBtn, "btn_Default_Gold_Large");
                pickerRow.Add(minusBtn);
                pickerRow.Add(previewLbl);
                pickerRow.Add(plusBtn);
                page.Add(pickerRow);

                var btnRow = new VisualElement();
                btnRow.style.flexDirection = FlexDirection.Row;
                btnRow.style.marginTop = 10;
                var proposeBtn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.UiClick);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.ProposeExtraTreasureSplit,
                        value: _extraSplitDraftHelper, seed: (ulong)split.Revision));
                }) { name = "extra-split-propose", text = "Teklifi Gönder" };
                StyleTableButton(proposeBtn, "btn_Default_Blue");
                btnRow.Add(proposeBtn);

                bool alreadyAccepted = (state.View.Viewer == split.Owner && split.OwnerAccepted) ||
                                       (state.View.Viewer == split.Helper && split.HelperAccepted);
                var acceptBtn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.Victory);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.RespondExtraTreasureSplit,
                        value: 1, seed: (ulong)split.Revision));
                }) { name = "extra-split-accept", text = alreadyAccepted ? "Onaylandı (Bekleniyor)" : "Teklifi Kabul Et" };
                acceptBtn.SetEnabled(!alreadyAccepted);
                StyleTableButton(acceptBtn, "btn_Default_Green_Large");
                btnRow.Add(acceptBtn);
                page.Add(btnRow);
            }

            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void UpdateThiefRollUi(ClientMatchState state)
        {
            var pending = state.PendingThiefRoll;
            if (pending == null)
            {
                if (_shownThiefRollRevision != 0 && _detail.Q("thief-roll-modal") != null) CloseDetail();
                _shownThiefRollRevision = 0;
                return;
            }
            if (_shownThiefRollRevision == pending.Revision && _detail.Q("thief-roll-modal") != null) return;
            _shownThiefRollRevision = pending.Revision;

            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();

            var page = new VisualElement { name = "thief-roll-modal" };
            page.AddToClassList("detail-page");
            string thiefName = state.Seats.FirstOrDefault(s => s.Id == pending.Thief)?.Name ?? "Hırsız";
            page.Add(new Label($"Hırsızlık Zarı — {thiefName}: {pending.Die}") { enableRichText = false });
            if (state.View.Viewer != pending.Thief)
            {
                page.Add(new Label($"{thiefName} Hileli Zar kararını veriyor...") { enableRichText = false });
            }
            else
            {
                var acceptBtn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.EscapeDice);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.ResolveThiefRoll,
                        value: pending.Die, seed: (ulong)pending.Revision));
                }) { name = "thief-roll-accept", text = $"Zarı Kabul Et ({pending.Die})" };
                StyleTableButton(acceptBtn, "btn_Default_Gold_Large");
                page.Add(acceptBtn);

                var loadedDie = state.View.Cards.FirstOrDefault(c =>
                    c.OwnerId == state.View.Viewer && c.Zone == CardZone.InHand &&
                    _definition(c)?.SpecialHandlerId == "loaded_die_set_face");
                if (loadedDie.Id.Value != 0)
                {
                    page.Add(new Label("Hileli Zar ile istediğin yüzü seç (4+ başarılı):") { enableRichText = false });
                    var faceRow = new VisualElement();
                    faceRow.style.flexDirection = FlexDirection.Row;
                    faceRow.style.flexWrap = Wrap.Wrap;
                    for (int f = 1; f <= 6; f++)
                    {
                        int face = f;
                        var fBtn = new Button(() =>
                        {
                            GameAudio.Play(SoundEffect.CardPlay);
                            _commands.TrySend(new MatchCommand(MatchCommandKind.ResolveThiefRoll,
                                loadedDie.Id, value: face, seed: (ulong)pending.Revision));
                        }) { name = "thief-loaded-die-" + face, text = face.ToString() };
                        StyleTableButton(fBtn, face >= 4 ? "btn_Default_Green_Large" : "btn_Default_Red");
                        faceRow.Add(fBtn);
                    }
                    page.Add(faceRow);
                }
            }
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenKneepadsTargetPicker(ClientSeatState[] candidates)
        {
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "kneepads-picker-modal" };
            page.AddToClassList("detail-page");
            page.Add(new Label("Cezbedici Dizlikler — Yardıma zorlanacak oyuncuyu seç (0 hazine):") { enableRichText = false });
            foreach (var seat in candidates)
            {
                var tid = seat.Id;
                var btn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    if (_commands.TrySend(new MatchCommand(MatchCommandKind.OfferCombatHelp, target: tid, value: 0)))
                        CloseDetail();
                }) { name = "kneepads-target-" + tid.Value, text = $"{seat.Name} (Sv. {seat.Level})" };
                StyleTableButton(btn, "btn_Default_Gold_Large");
                page.Add(btn);
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenDoorCurseChoiceModal(VisibleCard curseCard)
        {
            if (_state == null) return;
            var curse = _definition(curseCard);
            var viewer = _state.View.Viewer;
            var candidates = _state.View.Cards.Where(c => c.OwnerId == viewer &&
                CurseTargetRules.Matches(curse, _definition(c), c.Zone, c.Cursed)).ToArray();
            if (candidates.Length <= 1)
            {
                _commands.TrySend(new MatchCommand(MatchCommandKind.ResolveDoor,
                    candidates.Length == 1 ? candidates[0].Id : default));
                return;
            }
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "door-curse-picker" };
            page.AddToClassList("detail-page");
            page.Add(new Label((curse?.TitleTr ?? curseCard.CardId) + " — Feda edeceğin eşyayı seç:") { enableRichText = false });
            var list = new ScrollView();
            foreach (var c in candidates)
            {
                var def = _definition(c);
                var cid = c.Id;
                string gold = def?.GoldValue > 0 ? $" ({def.GoldValue} altın)" : "";
                var btn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    if (_commands.TrySend(new MatchCommand(MatchCommandKind.ResolveDoor, cid)))
                        CloseDetail();
                }) { name = "door-curse-card-" + cid.Value, text = (def?.TitleTr ?? c.CardId) + gold };
                StyleTableButton(btn, "btn_Default_Gold_Large");
                list.Add(btn);
            }
            page.Add(list);
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }
    }
}
