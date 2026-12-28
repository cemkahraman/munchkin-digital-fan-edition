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
        private int _shownOrcCurseRevision;
        private int _shownGenerosityRevision;
        private readonly List<PlayerId> _generosityDraftOrder = new List<PlayerId>();

        private void ResetOrcCurseUi()
        {
            _shownOrcCurseRevision = 0;
            if (_detail.Q("orc-curse-choice") != null) CloseDetail();
        }

        private void ResetGenerosityUi()
        {
            _shownGenerosityRevision = 0;
            _generosityDraftOrder.Clear();
            if (_detail.Q("generosity-choice") != null) CloseDetail();
        }

        private void UpdateGenerosityUi(ClientMatchState state)
        {
            var pending = state.PendingGenerosity;
            if (pending == null)
            {
                if (_shownGenerosityRevision != 0 && _detail.Q("generosity-choice") != null) CloseDetail();
                _shownGenerosityRevision = 0;
                _generosityDraftOrder.Clear();
                return;
            }
            if (_shownGenerosityRevision == pending.Revision && _detail.Q("generosity-choice") != null) return;
            _shownGenerosityRevision = pending.Revision;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "generosity-choice" };
            page.AddToClassList("detail-page");
            string targetName = state.Seats.FirstOrDefault(s => s.Id == pending.Target)?.Name ?? "Oyuncu";

            if (state.View.Viewer != pending.Target)
            {
                page.Add(new Label("Lanet! Cömertlik — " + targetName) { enableRichText = false });
                if (!pending.OrderConfirmed)
                    page.Add(new Label(targetName + " rakiplerin sırasını belirliyor...") { enableRichText = false });
                else
                {
                    string nextName = state.Seats.FirstOrDefault(s => s.Id == pending.RemainingOpponents[0])?.Name ?? "Rakip";
                    page.Add(new Label(targetName + " " + nextName + " oyuncusu için eşya seçiyor (" + pending.RemainingOpponents.Count + " rakip kaldı).") { enableRichText = false });
                }
            }
            else if (!pending.OrderConfirmed)
            {
                _generosityDraftOrder.Clear();
                foreach (var oppId in pending.RemainingOpponents) _generosityDraftOrder.Add(oppId);

                page.Add(new Label("Lanet! Cömertlik — 1. Adım: Sıra Belirle") { enableRichText = false });
                page.Add(new Label("Hangi sırayla eşya vereceğini seç (eşya yetmezse kalanlar elinden 2 rastgele kart çeker).") { enableRichText = false });

                var orderList = new VisualElement { name = "generosity-order-list" };
                orderList.style.marginTop = 6;
                orderList.style.marginBottom = 8;

                void RebuildOrderRows()
                {
                    orderList.Clear();
                    for (int i = 0; i < _generosityDraftOrder.Count; i++)
                    {
                        int idx = i;
                        PlayerId oppId = _generosityDraftOrder[i];
                        var oppSeat = state.Seats.FirstOrDefault(s => s.Id == oppId);
                        var row = new VisualElement { name = "generosity-order-row-" + oppId.Value };
                        row.style.flexDirection = FlexDirection.Row;
                        row.style.alignItems = Align.Center;
                        row.style.justifyContent = Justify.SpaceBetween;
                        row.style.marginBottom = 4;

                        var lbl = new Label($"{i + 1}. {oppSeat?.Name ?? "Rakip"} (Sv. {oppSeat?.Level ?? 1})") { enableRichText = false };
                        lbl.style.color = new Color(1f, 0.92f, 0.72f);
                        lbl.style.flexGrow = 1;
                        row.Add(lbl);

                        var upBtn = new Button(() =>
                        {
                            if (idx <= 0) return;
                            var tmp = _generosityDraftOrder[idx - 1];
                            _generosityDraftOrder[idx - 1] = _generosityDraftOrder[idx];
                            _generosityDraftOrder[idx] = tmp;
                            RebuildOrderRows();
                        }) { name = "generosity-up-" + oppId.Value, text = "▲" };
                        upBtn.SetEnabled(i > 0);
                        StyleTableButton(upBtn, "btn_Default_Gold_Large");
                        upBtn.style.minWidth = 44;
                        row.Add(upBtn);

                        var downBtn = new Button(() =>
                        {
                            if (idx >= _generosityDraftOrder.Count - 1) return;
                            var tmp = _generosityDraftOrder[idx + 1];
                            _generosityDraftOrder[idx + 1] = _generosityDraftOrder[idx];
                            _generosityDraftOrder[idx] = tmp;
                            RebuildOrderRows();
                        }) { name = "generosity-down-" + oppId.Value, text = "▼" };
                        downBtn.SetEnabled(i < _generosityDraftOrder.Count - 1);
                        StyleTableButton(downBtn, "btn_Default_Gold_Large");
                        downBtn.style.minWidth = 44;
                        row.Add(downBtn);

                        orderList.Add(row);
                    }
                }

                RebuildOrderRows();
                page.Add(orderList);

                var confirmBtn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.UiClick);
                    string orderText = string.Join(",", _generosityDraftOrder.Select(id => id.Value));
                    _commands.TrySend(new MatchCommand(MatchCommandKind.ResolveGenerosity,
                        value: 1, seed: (ulong)pending.Revision, text: orderText));
                }) { name = "generosity-confirm-order", text = "Sırayı Onayla" };
                StyleTableButton(confirmBtn, "btn_Default_Green_Large", lightText: true);
                page.Add(confirmBtn);
            }
            else
            {
                PlayerId currentOpp = pending.RemainingOpponents[0];
                string currentOppName = state.Seats.FirstOrDefault(s => s.Id == currentOpp)?.Name ?? "Rakip";
                page.Add(new Label("Lanet! Cömertlik — 2. Adım: Eşya Seçimi") { enableRichText = false });

                var orderStrip = string.Join(" → ", pending.RemainingOpponents.Select((id, idx) =>
                {
                    string n = state.Seats.FirstOrDefault(s => s.Id == id)?.Name ?? "Rakip";
                    return idx == 0 ? $"▶ {n} (Sıradaki)" : n;
                }));
                page.Add(new Label(orderStrip) { enableRichText = false });
                page.Add(new Label(currentOppName + " oyuncusuna vereceğin oyundaki eşyayı seç:") { enableRichText = false });

                var list = new ScrollView { name = "generosity-items" };
                var eligible = state.View.Cards.Where(c =>
                    c.OwnerId == pending.Target &&
                    c.Zone is CardZone.Equipped or CardZone.InBackpack &&
                    !c.Cursed &&
                    _definition(c) is CardDefinition d &&
                    (d.Category == CardCategory.Equipment || (d.Category == CardCategory.OneShot && d.GoldValue.HasValue)))
                    .OrderBy(c => c.Id.Value).ToArray();
                foreach (var item in eligible)
                {
                    var capturedItem = item;
                    var def = _definition(item);
                    string zoneLabel = item.Zone == CardZone.Equipped ? "Kuşanılı" : "Çanta";
                    string goldLabel = (def?.GoldValue ?? 0) > 0 ? def.GoldValue.Value + " Altın" : "Değersiz";
                    var itemBtn = new Button(() =>
                    {
                        GameAudio.Play(SoundEffect.CardPlay);
                        _commands.TrySend(new MatchCommand(MatchCommandKind.ResolveGenerosity,
                            capturedItem.Id, target: currentOpp, value: 0, seed: (ulong)pending.Revision));
                    }) { name = "generosity-item-" + capturedItem.Id.Value, text = (def?.TitleTr ?? capturedItem.CardId) + " · " + zoneLabel + " · " + goldLabel };
                    StyleTableButton(itemBtn, "btn_Default_Gold_Large");
                    list.Add(itemBtn);
                }
                page.Add(list);
            }
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenRingCursePicker(VisibleCard ring)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "ring-curse-picker" };
            page.AddToClassList("detail-page");
            page.Add(new Label("Dilek Yüzüğü — Kaldırılacak tek laneti seç"));
            var list = new ScrollView();
            if (_state.PendingOrcCurse != null)
            {
                var pDef = _definition(_state.PendingOrcCurse.Curse);
                var cancelPending = new Button(() =>
                {
                    if (_commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, ring.Id))) CloseDetail();
                }) { name = "ring-cancel-pending-curse", text = "Gelen Laneti İptal Et: " + (pDef?.TitleTr ?? _state.PendingOrcCurse.Curse.CardId) };
                StyleTableButton(cancelPending, "btn_Default_Green_Large");
                list.Add(cancelPending);
            }
            if (_state.Phase == TurnPhase.KickOpenTheDoor)
            {
                var revealedCurse = _state.View.Cards.FirstOrDefault(c =>
                    c.Zone == CardZone.RevealedOnTable && _definition(c)?.Category == CardCategory.Curse);
                if (revealedCurse.Id.Value != 0)
                {
                    var rcDef = _definition(revealedCurse);
                    var cancelDoor = new Button(() =>
                    {
                        if (_commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, ring.Id))) CloseDetail();
                    }) { name = "ring-cancel-door-curse", text = "Masadaki Laneti İptal Et: " + (rcDef?.TitleTr ?? revealedCurse.CardId) };
                    StyleTableButton(cancelDoor, "btn_Default_Green_Large");
                    list.Add(cancelDoor);
                }
            }
            foreach (var seat in _state.Seats.Where(seat => !seat.Dead))
            {
                var target = seat.Id;
                void AddChoice(string caption, string suffix, CardInstanceId item, ActiveCurseFlags flag)
                {
                    var button = new Button(() =>
                    {
                        if (_commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, ring.Id, item,
                            target: target, value: (int)flag))) CloseDetail();
                    }) { name = "ring-curse-" + target.Value + "-" + suffix, text = seat.Name + " · " + caption };
                    StyleTableButton(button, "btn_Default_Gold_Large");
                    list.Add(button);
                }
                foreach (var item in _state.View.Cards.Where(card => card.OwnerId == target && card.Cursed))
                    AddChoice("Lanetli Zamazingo: " + (_definition(item)?.TitleTr ?? item.CardId), item.Id.Value.ToString(), item.Id, ActiveCurseFlags.None);
                foreach (ActiveCurseFlags flag in System.Enum.GetValues(typeof(ActiveCurseFlags)))
                    if (flag != ActiveCurseFlags.None && (seat.ActiveCurses & flag) != 0)
                    {
                        string label = flag switch {
                            ActiveCurseFlags.ChickenOnHead => "Kafandaki Tavuk",
                            ActiveCurseFlags.MalignMirror => "Uğursuz Ayna",
                            ActiveCurseFlags.NoHelper => "Yardımcı alamama",
                            ActiveCurseFlags.NoFootwear => "Ayakkabı giyememe",
                            ActiveCurseFlags.NoTreasure => "Hazine alamama",
                            ActiveCurseFlags.Necrophobia => "Ölü Korkusu",
                            ActiveCurseFlags.TinyHands => "Minimini Eller",
                            ActiveCurseFlags.GenderPenalty => "Cinsiyet lanetinin savaş cezası",
                            ActiveCurseFlags.NoHandItemsNextCombat => "El eşyalarının sonraki savaşta etkisiz kalması",
                            _ => flag.ToString()
                        };
                        AddChoice(label, flag.ToString(), default, flag);
                    }
            }
            page.Add(list);
            if (list.childCount == 0) page.Add(new Label("Kaldırılabilecek aktif lanet yok."));
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void UpdateOrcCurseUi(ClientMatchState state)
        {
            var pending = state.PendingOrcCurse;
            if (pending == null)
            {
                if (_shownOrcCurseRevision != 0 && _detail.Q("orc-curse-choice") != null) CloseDetail();
                _shownOrcCurseRevision = 0;
                return;
            }
            if (_shownOrcCurseRevision == pending.Revision && _detail.Q("orc-curse-choice") != null) return;
            _shownOrcCurseRevision = pending.Revision;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "orc-curse-choice" };
            page.AddToClassList("detail-page");
            string target = state.Seats.FirstOrDefault(seat => seat.Id == pending.Target)?.Name ?? "Ork";
            var definition = _definition(pending.Curse);
            page.Add(new Label((definition?.TitleTr ?? pending.Curse.CardId) + " — " + target) { enableRichText = false });
            if (pending.ChosenTarget.Value != 0)
            {
                var card = state.View.Cards.FirstOrDefault(card => card.Id == pending.ChosenTarget);
                if (card.Id.Value != 0)
                    page.Add(new Label("Seçilen hedef: " + (_definition(card)?.TitleTr ?? card.CardId)) { enableRichText = false });
            }
            var viewerRing = state.View.Cards.FirstOrDefault(c =>
                c.OwnerId == state.View.Viewer && c.Zone == CardZone.InHand &&
                _definition(c)?.SpecialHandlerId == "cancel_any_curse");
            if (state.View.Viewer != pending.Target)
                page.Add(new Label(target + " laneti kabul edip etmeyeceğine karar veriyor."));
            else
            {
                page.Add(new Label("Lanet henüz uygulanmadı. Kabul edebilir, Ork isen 1 seviye ödeyebilir veya Dilek Yüzüğü ile iptal edebilirsin."));
                void Resolve(bool pay)
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.ResolveOrcCurse,
                        value: pay ? 1 : 0, seed: (ulong)pending.Revision));
                }
                var accept = new Button(() => Resolve(false)) { name = "orc-curse-accept", text = "Laneti kabul et" };
                StyleTableButton(accept, "btn_Default_Red");
                page.Add(accept);
                if (pending.CanPay)
                {
                    var pay = new Button(() => Resolve(true)) { name = "orc-curse-pay", text = "1 seviye öde — Laneti iptal et" };
                    StyleTableButton(pay, "btn_Default_Green_Large");
                    page.Add(pay);
                }
            }
            if (viewerRing.Id.Value != 0)
            {
                var ringBtn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.CardPlay);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, viewerRing.Id));
                }) { name = "orc-curse-wishing-ring", text = "Dilek Yüzüğü ile Laneti İptal Et" };
                StyleTableButton(ringBtn, "btn_Default_Green_Large");
                page.Add(ringBtn);
            }
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenPlayerCurseTargetPicker(VisibleCard curseCard)
        {
            if (_state == null) return;
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "curse-player-picker" };
            page.AddToClassList("detail-page");
            var curse = _definition(curseCard);
            page.Add(new Label((curse?.TitleTr ?? curseCard.CardId) + " — Hedef oyuncuyu seç") { enableRichText = false });
            foreach (var seat in _state.Seats.Where(seat => !seat.Dead))
            {
                var id = seat.Id;
                var button = new Button(() => OpenCurseCardChoice(curseCard, id))
                { name = "curse-target-" + id.Value, text = seat.Name + " (Sv. " + seat.Level + ")" };
                StyleTableButton(button, "btn_Default_Gold_Large");
                page.Add(button);
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void OpenCurseCardChoice(VisibleCard curseCard, PlayerId player)
        {
            if (_state == null) return;
            var curse = _definition(curseCard);
            if (!CurseTargetRules.RequiresCardTarget(curse))
            {
                SendTargetedCurse(curseCard, player, default);
                return;
            }
            var candidates = _state.View.Cards.Where(card => card.OwnerId == player &&
                CurseTargetRules.Matches(curse, _definition(card), card.Zone, card.Cursed)).ToArray();
            _detail.Clear();
            var page = new VisualElement { name = "curse-card-picker" };
            page.AddToClassList("detail-page");
            string name = _state.Seats.FirstOrDefault(seat => seat.Id == player)?.Name ?? "Oyuncu";
            page.Add(new Label((curse?.TitleTr ?? curseCard.CardId) + " — " + name + " üzerindeki kartı seç")
            { enableRichText = false });
            if (curse?.CardId == "base_truly_obnoxious_curse")
                page.Add(new Label("En yüksek bonuslu uygun eşyayı seç. Eşitlik varsa hangisini kaybedeceğine sen karar verirsin."));
            var list = new ScrollView();
            foreach (var card in candidates)
            {
                var choice = card;
                var def = _definition(card);
                var button = new Button(() => SendTargetedCurse(curseCard, player, choice.Id))
                { name = "curse-card-" + card.Id.Value, text = def?.TitleTr ?? card.CardId };
                StyleTableButton(button, "btn_Default_Gold_Large");
                list.Add(button);
            }
            page.Add(list);
            if (candidates.Length == 0)
            {
                page.Add(new Label("Bu oyuncuda lanetin etkileyebileceği uygun kart yok."));
                var noEffect = new Button(() => SendTargetedCurse(curseCard, player, default))
                { name = "curse-no-target", text = "Laneti yine de oyna" };
                StyleTableButton(noEffect, "btn_Default_Gold_Large");
                page.Add(noEffect);
            }
            var back = new Button(() => OpenPlayerCurseTargetPicker(curseCard)) { text = "Oyuncu seçimine dön" };
            StyleTableButton(back, "btn_Default_Blue");
            page.Add(back);
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }

        private void SendTargetedCurse(VisibleCard curse, PlayerId player, CardInstanceId target)
        {
            GameAudio.Play(SoundEffect.CardPlay);
            if (_commands.TrySend(new MatchCommand(MatchCommandKind.PlayCurse, curse.Id, target, target: player)))
                CloseDetail();
        }

        private void OpenHalflingSalePicker(IReadOnlyList<CardInstanceId> selected)
        {
            if (_state == null || selected == null || selected.Count == 0) return;
            var ids = selected.Distinct().ToArray();
            var selections = ids.Select(id => new MatchCardSelection(id)).ToArray();
            var self = _state.Seats.First(seat => seat.Id == _state.View.Viewer);
            if (!self.HalflingSaleAvailable)
            {
                if (_commands.TrySend(new MatchCommand(MatchCommandKind.SellItems, cards: selections))) CloseDetail();
                return;
            }
            var cards = _state.View.Cards.Where(card => card.OwnerId == self.Id && ids.Contains(card.Id)).ToArray();
            int total = cards.Sum(card => _definition(card)?.GoldValue ?? 0);
            _inventoryCards = null;
            _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "halfling-sale-picker" };
            page.AddToClassList("detail-page");
            page.Add(new Label("Buçukluk — Bu tur bir eşyanı iki katı değerine satabilirsin."));
            void AddSale(string caption, string buttonName, CardInstanceId doubled, int gold)
            {
                var button = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.Equip);
                    if (_commands.TrySend(new MatchCommand(MatchCommandKind.SellItems, otherCard: doubled, cards: selections)))
                        CloseDetail();
                }) { name = buttonName, text = caption };
                button.SetEnabled(gold >= 1000 && self.Level + gold / 1000 < 10);
                StyleTableButton(button, "btn_Default_Gold_Large");
                page.Add(button);
            }
            AddSale("Normal sat (" + total + " altın)", "halfling-sale-normal", default, total);
            foreach (var card in cards)
            {
                var def = _definition(card);
                if ((def?.GoldValue ?? 0) <= 0) continue;
                int gold = def.GoldValue.Value;
                AddSale(def.TitleTr + ": " + gold + " → " + (gold * 2) + " altın (toplam " + (total + gold) + ")",
                    "halfling-sale-" + card.Id.Value, card.Id, total + gold);
            }
            AddButton(page, "inspect_close", CloseDetail);
            _detail.Add(page);
            _detail.style.display = DisplayStyle.Flex;
        }
    }
}
