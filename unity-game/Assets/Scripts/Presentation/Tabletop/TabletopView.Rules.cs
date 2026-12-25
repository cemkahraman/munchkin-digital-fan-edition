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

        private void ResetOrcCurseUi()
        {
            _shownOrcCurseRevision = 0;
            if (_detail.Q("orc-curse-choice") != null) CloseDetail();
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
