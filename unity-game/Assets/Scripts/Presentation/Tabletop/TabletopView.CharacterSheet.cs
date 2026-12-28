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
        private static readonly (string Key, string LabelTr, CardSlot Slot)[] PaperDollSlotSpecs =
        {
            ("head", "Başlık", CardSlot.Head),
            ("armor", "Zırh", CardSlot.Armor),
            ("foot", "Ayakkabı", CardSlot.Footwear),
            ("hand1", "Sol El", CardSlot.Hand1),
            ("hand2", "Sağ El", CardSlot.Hand1)
        };

        private void BuildSeatCharacterSheet(
            ClientSeatState seat,
            int offset,
            int count,
            int handSize,
            int doorCount,
            int treasureCount,
            bool active)
        {
            bool isViewer = offset == 0;
            double angle = 2 * Math.PI * offset / count;
            float x = isViewer ? 13.75f : (float)(50 - 38 * Math.Sin(angle));
            float y = isViewer ? 104f : (float)(44 + 33 * Math.Cos(angle));

            var pod = new VisualElement { name = "seat-" + seat.Id.Value };
            pod.AddToClassList("seat");
            pod.EnableInClassList("active-seat", active);
            pod.EnableInClassList("viewer-seat", isViewer);
            pod.EnableInClassList("opponent-seat", !isViewer);
            pod.style.left = Length.Percent(x);
            pod.style.top = Length.Percent(y);

            if (active)
            {
                _stone.style.left = Length.Percent(x);
                _stone.style.top = Length.Percent(y);
            }

            VisibleCard[] seatCards = _state?.View?.Cards?
                .Where(c => c.OwnerId == seat.Id && c.Zone is CardZone.Equipped or CardZone.InBackpack)
                .ToArray() ?? Array.Empty<VisibleCard>();

            VisibleCard[] identityItems = seatCards
                .Where(c => c.Zone == CardZone.Equipped && IsIdentity(_definition(c)))
                .ToArray();
            VisibleCard[] gearItems = seatCards
                .Where(c => c.Zone == CardZone.Equipped && !IsIdentity(_definition(c)))
                .ToArray();
            VisibleCard[] bagItems = seatCards
                .Where(c => c.Zone == CardZone.InBackpack)
                .ToArray();

            if (isViewer)
            {
                BuildViewerConsole(pod, seat, identityItems, gearItems, bagItems, active);
            }
            else
            {
                BuildOpponentMat(pod, seat, identityItems, gearItems, bagItems, handSize, doorCount, treasureCount, active);
            }

            _seats.Add(pod);
        }

        private void BuildViewerConsole(
            VisualElement pod,
            ClientSeatState seat,
            VisibleCard[] identityItems,
            VisibleCard[] gearItems,
            VisibleCard[] bagItems,
            bool active)
        {
            int sid = seat.Id.Value;
            bool preparing = _state?.Phase == TurnPhase.CharacterPreparation;
            bool ownTurn = _state != null && _state.ActivePlayer == _state.View.Viewer;
            bool canManageGear = preparing || (ownTurn && _state?.Phase is TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor
                or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate);

            AddActiveCursesStripIfAny(pod, seat);

            // 1. Header Strip: Portrait Medallion + Name/Gender + Twin Level & Combat Power Crests
            var head = new VisualElement();
            head.AddToClassList("seat-head");
            head.AddToClassList("viewer-sheet-head");
            head.Add(BuildPortraitMedallion(seat, active, isViewer: true, pod));

            var identityCol = new VisualElement();
            identityCol.AddToClassList("viewer-title-col");
            var nameRow = new VisualElement();
            nameRow.AddToClassList("seat-name-row");
            var seatNameLbl = new Label(seat.Name) { enableRichText = false, name = "name-" + sid };
            if (TableArt.TitleFont != null) seatNameLbl.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            seatNameLbl.style.flexShrink = 1;
            seatNameLbl.style.overflow = Overflow.Hidden;
            nameRow.Add(seatNameLbl);

            var gender = new Label(seat.Gender == 1 ? "♀ Kadın" : seat.Gender == 2 ? "♂ Erkek" : "—")
            {
                name = "gender-" + sid,
                tooltip = "Güncel karakter cinsiyeti"
            };
            gender.AddToClassList("gender-badge");
            nameRow.Add(gender);
            identityCol.Add(nameRow);

            var breakdownLbl = new Label($"{seat.Level} Sv + {seat.GearBonus} Eşya") { enableRichText = false };
            breakdownLbl.AddToClassList("viewer-power-breakdown");
            if (preparing)
            {
                breakdownLbl.name = "preparation-seat-" + sid;
                breakdownLbl.text += " · " + _text.Get(seat.Ready ? "preparation_seat_ready" : "preparation_seat_building");
                breakdownLbl.style.color = seat.Ready ? new Color(0.55f, 1f, 0.55f) : new Color(1f, 0.85f, 0.45f);
            }
            identityCol.Add(breakdownLbl);
            head.Add(identityCol);

            // Twin Crests: Level (Sv. X/10) + Total Combat Power (⚔ Y)
            var crestsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            crestsRow.AddToClassList("viewer-crests-row");

            var lvCrest = new VisualElement { name = "level-crest-" + sid, pickingMode = PickingMode.Ignore };
            lvCrest.AddToClassList("viewer-level-crest");
            var lvBg = TableArt.SeatTexture("levelBase_New");
            if (lvBg != null) lvCrest.style.backgroundImage = new StyleBackground(lvBg);
            var lvVal = new Label($"Sv.{seat.Level}/10") { name = "level-crest-val-" + sid, pickingMode = PickingMode.Ignore };
            lvVal.AddToClassList("viewer-crest-val");
            if (TableArt.TitleFont != null) lvVal.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            lvCrest.Add(lvVal);
            crestsRow.Add(lvCrest);

            var pwCrest = new VisualElement { name = "power-crest-" + sid, pickingMode = PickingMode.Ignore };
            pwCrest.AddToClassList("viewer-power-crest");
            var pwBg = TableArt.CombatTexture("Icon_Strength");
            if (pwBg != null) pwCrest.style.backgroundImage = new StyleBackground(pwBg);
            var pwVal = new Label((seat.Level + seat.GearBonus).ToString()) { name = "power-crest-val-" + sid, pickingMode = PickingMode.Ignore };
            pwVal.AddToClassList("viewer-power-val");
            if (TableArt.TitleFont != null) pwVal.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            pwCrest.Add(pwVal);
            crestsRow.Add(pwCrest);

            head.Add(crestsRow);
            pod.Add(head);

            // 2. Main Console Body (#rack-{id}) preserving #identity-{id}, #gear-{id}, #bag-{id}
            var rack = new VisualElement { name = "rack-" + sid };
            rack.AddToClassList("viewer-console-body");

            // Top sub-row inside console: Identity real cards (Left) + Paper-Doll 5 Equipment Slots (Right)
            var upperBody = new VisualElement();
            upperBody.AddToClassList("viewer-upper-body");

            // 2A. Identity Column (Race / Class real physical cards)
            var idCol = new VisualElement();
            idCol.AddToClassList("inventory-group");
            idCol.AddToClassList("viewer-identity-col");
            var idBtn = new Button(() => InspectInventory(seat.Name + " · Kimlik", identityItems))
            {
                name = "inventory-identity-" + sid,
                text = "Kimlik · " + identityItems.Length,
                tooltip = "Irk ve Sınıf kartlarını tam boyutta aç"
            };
            idBtn.AddToClassList("sheet-section-btn");
            idCol.Add(idBtn);

            var idHost = new VisualElement { name = "identity-" + sid };
            idHost.AddToClassList("viewer-identity-slots");
            if (identityItems.Length == 0)
            {
                var humanLbl = new Label("İnsan\nSınıfsız") { pickingMode = PickingMode.Ignore };
                humanLbl.AddToClassList("identity-empty-hint");
                idHost.Add(humanLbl);
            }
            else
            {
                for (int i = 0; i < identityItems.Length; i++)
                {
                    var cardEl = BuildRealMiniCard(idHost, identityItems[i]);
                    if (i >= 2) cardEl.style.display = DisplayStyle.None;
                }
                if (identityItems.Length > 2)
                {
                    var more = BuildOverflowBadge("inventory-more-identity-" + sid, identityItems.Length - 2,
                        () => InspectInventory(seat.Name + " · Kimlik", identityItems));
                    idCol.Add(more);
                }
            }
            idCol.Add(idHost);
            upperBody.Add(idCol);

            // 2B. Paper-Doll 5 Equipment Slots Column (#gear-{id})
            var gearCol = new VisualElement();
            gearCol.AddToClassList("inventory-group");
            gearCol.AddToClassList("viewer-gear-col");

            var gearHeader = new VisualElement();
            gearHeader.AddToClassList("viewer-gear-header");
            var gearBtn = new Button(() => InspectInventory(seat.Name + " · Kuşanılmış", gearItems))
            {
                name = "inventory-gear-" + sid,
                text = "Kuşanılmış · " + gearItems.Length,
                tooltip = "Kuşanılmış tüm gerçek kartları tam boyutta göster"
            };
            gearBtn.AddToClassList("sheet-section-btn");
            gearHeader.Add(gearBtn);

            bool isDwarf = identityItems.Any(c => _definition(c)?.SpecialHandlerId == "race_dwarf");
            int bigCount = gearItems.Count(c =>
            {
                CardDefinition d = _definition(c);
                return d != null && d.IsBig && d.CountsTowardBigLimit && !c.Cheated && !c.HirelingCarried;
            });
            var bigBadge = new Label(isDwarf ? "Büyük: ∞" : $"Büyük: {bigCount}/1")
            {
                name = "big-item-badge-" + sid,
                pickingMode = PickingMode.Ignore
            };
            bigBadge.AddToClassList("sheet-meta-pill");
            gearHeader.Add(bigBadge);

            bool hasHireling = gearItems.Any(c => _definition(c)?.SpecialHandlerId == "hireling");
            if (hasHireling)
            {
                var hireBadge = new Label("Hamal") { name = "hireling-badge-" + sid, pickingMode = PickingMode.Ignore };
                hireBadge.AddToClassList("sheet-meta-pill");
                hireBadge.AddToClassList("sheet-hireling-pill");
                gearHeader.Add(hireBadge);
            }
            gearCol.Add(gearHeader);

            var gearGrid = new VisualElement { name = "gear-" + sid };
            gearGrid.AddToClassList("paper-doll-grid");
            PopulatePaperDollSlots(gearGrid, sid, seat.Name, gearItems);
            gearCol.Add(gearGrid);

            upperBody.Add(gearCol);
            rack.Add(upperBody);

            // 2C. Bottom Drawer: 90-Degree Sideways Real-Card Backpack (#bag-{id})
            var bagDrawer = new VisualElement();
            bagDrawer.AddToClassList("inventory-group");
            bagDrawer.AddToClassList("backpack-drawer");

            var bagBtn = new Button(() => InspectInventory(seat.Name + " · Çanta", bagItems))
            {
                name = "inventory-bag-" + sid,
                text = $"Çanta (90°) · {bagItems.Length}",
                tooltip = "Yan çevrilmiş pasif çanta kartlarını tam boyutta aç"
            };
            bagBtn.AddToClassList("sheet-section-btn");
            bagBtn.AddToClassList("backpack-drawer-btn");
            bagDrawer.Add(bagBtn);

            var bagRow = new VisualElement { name = "bag-" + sid };
            bagRow.AddToClassList("backpack-cards-row");
            if (bagItems.Length == 0)
            {
                var emptyBag = new Label("Pasif eşya yok") { pickingMode = PickingMode.Ignore };
                emptyBag.AddToClassList("backpack-empty-hint");
                bagRow.Add(emptyBag);
            }
            else
            {
                for (int i = 0; i < bagItems.Length; i++)
                {
                    VisibleCard bagCard = bagItems[i];
                    var row = BuildRealMiniCard(bagRow, bagCard);
                    row.AddToClassList("backpack");
                    row.AddToClassList("backpack-sideways");
                    if (canManageGear)
                        AddButton(row, "table_equip", () => Send(MatchCommandKind.Equip, bagCard.Id));
                    if (i >= 3) row.style.display = DisplayStyle.None;
                }
                if (bagItems.Length > 3)
                {
                    bagDrawer.Add(BuildOverflowBadge("inventory-more-bag-" + sid, bagItems.Length - 3,
                        () => InspectInventory(seat.Name + " · Çanta", bagItems)));
                }
            }
            bagDrawer.Add(bagRow);
            rack.Add(bagDrawer);

            pod.Add(rack);
        }

        private void PopulatePaperDollSlots(VisualElement gearGrid, int sid, string seatName, VisibleCard[] gearItems)
        {
            var presentIds = new HashSet<CardInstanceId>(gearItems.Select(c => c.Id));
            VisibleCard[] primaryItems = gearItems
                .Where(c => !c.AttachedToCardId.HasValue || !presentIds.Contains(c.AttachedToCardId.Value) || c.AttachedToCardId.Value == c.Id)
                .ToArray();

            var used = new HashSet<CardInstanceId>();

            VisibleCard? PickFirst(Func<CardDefinition, VisibleCard, bool> predicate)
            {
                foreach (VisibleCard item in primaryItems)
                {
                    if (used.Contains(item.Id)) continue;
                    CardDefinition def = _definition(item);
                    if (predicate(def, item))
                    {
                        used.Add(item.Id);
                        return item;
                    }
                }
                return null;
            }

            VisibleCard? headItem = PickFirst((d, _) => d?.Slot == CardSlot.Head);
            VisibleCard? armorItem = PickFirst((d, _) => d?.Slot == CardSlot.Armor);
            VisibleCard? footItem = PickFirst((d, _) => d?.Slot == CardSlot.Footwear);

            // Hand slots: check uncheated, non-hireling Two-Handed weapon first
            VisibleCard? normalTwoHand = PickFirst((d, c) => d?.Slot == CardSlot.Hand2 && !c.Cheated && !c.HirelingCarried);
            VisibleCard? hand1Item;
            VisibleCard? hand2Item = null;
            bool hand2LinkedToTwoHanded = false;

            if (normalTwoHand.HasValue)
            {
                hand1Item = normalTwoHand;
                hand2LinkedToTwoHanded = true;
            }
            else
            {
                hand1Item = PickFirst((d, _) => d?.Slot is CardSlot.Hand1 or CardSlot.Hand2);
                hand2Item = PickFirst((d, _) => d?.Slot is CardSlot.Hand1 or CardSlot.Hand2);
            }

            VisibleCard?[] assigned = { headItem, armorItem, footItem, hand1Item, hand2Item };

            for (int i = 0; i < PaperDollSlotSpecs.Length; i++)
            {
                var spec = PaperDollSlotSpecs[i];
                var slotBox = new VisualElement { name = $"slot-{spec.Key}-{sid}" };
                slotBox.AddToClassList("paper-doll-slot");

                if (i == 4 && hand2LinkedToTwoHanded && hand1Item.HasValue)
                {
                    slotBox.AddToClassList("slot-occupied");
                    slotBox.AddToClassList("slot-two-handed-linked");
                    var linkTex = TableArt.SlotSilhouetteTexture(CardSlot.Hand2);
                    if (linkTex != null)
                    {
                        var icon = new Image { image = linkTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        icon.AddToClassList("slot-silhouette-icon");
                        icon.style.opacity = 0.85f;
                        slotBox.Add(icon);
                    }
                    string weaponName = _definition(hand1Item.Value)?.TitleTr ?? "Çift El";
                    var linkLbl = new Label("Çift El\nBağlı")
                    {
                        pickingMode = PickingMode.Ignore,
                        tooltip = weaponName + " iki eli birden kullanıyor."
                    };
                    linkLbl.AddToClassList("slot-empty-label");
                    slotBox.Add(linkLbl);
                }
                else if (assigned[i].HasValue)
                {
                    slotBox.AddToClassList("slot-occupied");
                    BuildRealMiniCard(slotBox, assigned[i].Value);
                }
                else
                {
                    slotBox.AddToClassList("slot-empty");
                    var silTex = TableArt.SlotSilhouetteTexture(spec.Slot);
                    if (silTex != null)
                    {
                        var icon = new Image { image = silTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        icon.AddToClassList("slot-silhouette-icon");
                        slotBox.Add(icon);
                    }
                    var emptyLbl = new Label(spec.LabelTr) { pickingMode = PickingMode.Ignore };
                    emptyLbl.AddToClassList("slot-empty-label");
                    slotBox.Add(emptyLbl);
                }

                gearGrid.Add(slotBox);
            }

            // Keep any extra/slotless/attached equipped cards inside #gear-{id} so no equipped card is lost from DOM or UI
            VisibleCard[] remaining = gearItems.Where(c => !used.Contains(c.Id)).ToArray();
            if (remaining.Length > 0)
            {
                var extraHost = new VisualElement { name = "slot-extra-" + sid };
                extraHost.AddToClassList("paper-doll-extra-host");
                for (int i = 0; i < remaining.Length; i++)
                {
                    var extraEl = BuildRealMiniCard(extraHost, remaining[i]);
                    if (i >= 1) extraEl.style.display = DisplayStyle.None;
                }
                if (remaining.Length > 1)
                {
                    extraHost.Add(BuildOverflowBadge("inventory-more-gear-" + sid, remaining.Length - 1,
                        () => InspectInventory(seatName + " · Kuşanılmış", gearItems)));
                }
                gearGrid.Add(extraHost);
            }
        }

        private void BuildOpponentMat(
            VisualElement pod,
            ClientSeatState seat,
            VisibleCard[] identityItems,
            VisibleCard[] gearItems,
            VisibleCard[] bagItems,
            int handSize,
            int doorCount,
            int treasureCount,
            bool active)
        {
            int sid = seat.Id.Value;
            bool isLv9Danger = seat.Level >= 9;
            pod.EnableInClassList("level-9-danger", isLv9Danger);

            if (isLv9Danger)
            {
                var crown = new Label("★ Sv. 9! · KAZANMA EŞİĞİ")
                {
                    name = "lv9-crown-" + sid,
                    pickingMode = PickingMode.Ignore,
                    enableRichText = false
                };
                crown.AddToClassList("lv9-crown-banner");
                if (TableArt.TitleFont != null) crown.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                pod.Add(crown);
            }

            AddActiveCursesStripIfAny(pod, seat);

            var head = new VisualElement();
            head.AddToClassList("seat-head");
            head.Add(BuildPortraitMedallion(seat, active, isViewer: false, pod));

            var identity = new VisualElement();
            identity.style.flexShrink = 1;
            identity.style.minWidth = 0;

            var nameRow = new VisualElement();
            nameRow.AddToClassList("seat-name-row");
            var seatNameLbl = new Label(seat.Name) { enableRichText = false, name = "name-" + sid };
            if (TableArt.TitleFont != null) seatNameLbl.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            seatNameLbl.style.flexShrink = 1;
            seatNameLbl.style.overflow = Overflow.Hidden;
            nameRow.Add(seatNameLbl);

            var gender = new Label(seat.Gender == 1 ? "♀ Kadın" : seat.Gender == 2 ? "♂ Erkek" : "—")
            {
                name = "gender-" + sid,
                tooltip = "Güncel karakter cinsiyeti"
            };
            gender.AddToClassList("gender-badge");
            nameRow.Add(gender);
            identity.Add(nameRow);

            var statsRow = new VisualElement();
            statsRow.AddToClassList("opponent-stats-row");
            var stats = new Label(string.Format(_text.Get("seat_stats"), seat.Level, seat.GearBonus));
            if (_state?.Phase == TurnPhase.CharacterPreparation)
            {
                stats.name = "preparation-seat-" + sid;
                stats.text += " · " + _text.Get(seat.Ready ? "preparation_seat_ready" : "preparation_seat_building");
                stats.style.color = seat.Ready ? new Color(0.55f, 1f, 0.55f) : new Color(1f, 0.85f, 0.45f);
            }
            statsRow.Add(stats);
            statsRow.Add(BuildOpponentSlotPips(sid, gearItems));
            identity.Add(statsRow);
            head.Add(identity);

            var strengthTex = TableArt.CombatTexture("Icon_Strength");
            if (strengthTex != null)
            {
                var badge = new VisualElement { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("seat-strength-badge");
                var badgeImg = new Image { image = strengthTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                badgeImg.style.position = Position.Absolute;
                badgeImg.style.left = 0; badgeImg.style.right = 0; badgeImg.style.top = 0; badgeImg.style.bottom = 0;
                badge.Add(badgeImg);
                var sVal = new Label((seat.Level + seat.GearBonus).ToString()) { pickingMode = PickingMode.Ignore };
                sVal.AddToClassList("seat-strength-val");
                if (TableArt.TitleFont != null) sVal.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                badge.Add(sVal);
                head.Add(badge);
            }

            head.Add(BuildHiddenHandSummary(handSize, doorCount, treasureCount));
            pod.Add(head);

            var rack = new VisualElement { name = "rack-" + sid };
            rack.AddToClassList("rack");
            (string Key, string Title, VisibleCard[] Items)[] sections =
            {
                ("identity", "Kimlik", identityItems),
                ("gear", "Kuşanılmış", gearItems),
                ("bag", "Çanta", bagItems)
            };
            foreach (var sec in sections)
            {
                var group = new VisualElement();
                group.AddToClassList("inventory-group");
                var expand = new Button(() => InspectInventory(seat.Name + " · " + sec.Title, sec.Items))
                {
                    name = $"inventory-{sec.Key}-{sid}",
                    text = $"{sec.Title} · {sec.Items.Length}",
                    tooltip = "Bütün açık gerçek kartları göster"
                };
                group.Add(expand);

                var cardsHost = new VisualElement { name = $"{sec.Key}-{sid}" };
                cardsHost.AddToClassList("inventory-cards");
                cardsHost.AddToClassList("opponent-real-cards");
                for (int i = 0; i < sec.Items.Length; i++)
                {
                    var cardEl = BuildRealMiniCard(cardsHost, sec.Items[i], isOpponent: true);
                    if (sec.Key == "bag")
                    {
                        cardEl.AddToClassList("backpack");
                        cardEl.AddToClassList("backpack-sideways");
                    }
                    if (i >= 1) cardEl.style.display = DisplayStyle.None;
                }
                group.Add(cardsHost);

                if (sec.Items.Length > 1)
                {
                    group.Add(BuildOverflowBadge($"inventory-more-{sec.Key}-{sid}", sec.Items.Length - 1,
                        () => InspectInventory(seat.Name + " · " + sec.Title, sec.Items)));
                }
                rack.Add(group);
            }
            pod.Add(rack);
        }

        private VisualElement BuildOpponentSlotPips(int sid, VisibleCard[] gearItems)
        {
            bool hasHead = false, hasArmor = false, hasFoot = false;
            int handUnits = 0;
            foreach (VisibleCard item in gearItems)
            {
                if (item.Cheated || item.HirelingCarried) continue;
                CardDefinition def = _definition(item);
                if (def == null) continue;
                switch (def.Slot)
                {
                    case CardSlot.Head: hasHead = true; break;
                    case CardSlot.Armor: hasArmor = true; break;
                    case CardSlot.Footwear: hasFoot = true; break;
                    case CardSlot.Hand1: handUnits += 1; break;
                    case CardSlot.Hand2: handUnits += 2; break;
                }
            }

            bool[] filled = { hasHead, hasArmor, hasFoot, handUnits >= 1, handUnits >= 2 };
            var pipsRow = new VisualElement { name = "opp-pips-" + sid, pickingMode = PickingMode.Ignore };
            pipsRow.AddToClassList("opponent-pips-row");

            for (int i = 0; i < PaperDollSlotSpecs.Length; i++)
            {
                var spec = PaperDollSlotSpecs[i];
                var pip = new VisualElement
                {
                    name = $"opp-pip-{spec.Key}-{sid}",
                    tooltip = $"{spec.LabelTr}: {(filled[i] ? "Dolu" : "Boş")}"
                };
                pip.AddToClassList("opponent-slot-pip");
                pip.AddToClassList(filled[i] ? "pip-filled" : "pip-empty");
                var tex = TableArt.SlotSilhouetteTexture(spec.Slot);
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.AddToClassList("opponent-pip-icon");
                    pip.Add(img);
                }
                pipsRow.Add(pip);
            }
            return pipsRow;
        }

        private VisualElement BuildRealMiniCard(VisualElement parent, VisibleCard card, bool isOpponent = false)
        {
            var row = CardRow(parent, card, isFan: false, isMini: true, isOpponentMini: isOpponent);
            row.AddToClassList("sheet-mini-card");
            return row;
        }

        private VisualElement BuildPortraitMedallion(ClientSeatState seat, bool active, bool isViewer, VisualElement pod)
        {
            var portraitWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            portraitWrap.AddToClassList("seat-portrait-wrap");
            var baseTex = TableArt.SeatTexture("avatarBase");
            if (baseTex != null)
                portraitWrap.style.backgroundImage = new StyleBackground(baseTex);

            if (active)
            {
                var glowTex = TableArt.CombatTexture("StrengthGlow");
                if (glowTex != null)
                {
                    var glow = new VisualElement { pickingMode = PickingMode.Ignore };
                    glow.AddToClassList("seat-portrait-glow");
                    glow.style.backgroundImage = new StyleBackground(glowTex);
                    portraitWrap.Add(glow);
                }
                var banner = new Label(isViewer ? "★ SIRA SENDE" : "★ SIRA ONDA") { pickingMode = PickingMode.Ignore };
                banner.AddToClassList("active-turn-banner");
                if (TableArt.TitleFont != null) banner.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                pod.Add(banner);
            }

            var portrait = TableArt.Avatar(seat.Avatar);
            portrait.AddToClassList("portrait");
            portrait.EnableInClassList("active-portrait", active);
            portraitWrap.Add(portrait);
            return portraitWrap;
        }

        private VisualElement BuildHiddenHandSummary(int handSize, int doorCount, int treasureCount)
        {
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
            return hidden;
        }

        private void AddActiveCursesStripIfAny(VisualElement pod, ClientSeatState seat)
        {
            if (seat.ActiveCurses == ActiveCurseFlags.None) return;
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

        private static Button BuildOverflowBadge(string name, int extraCount, Action onClick)
        {
            var more = new Button(onClick)
            {
                name = name,
                text = "+" + extraCount,
                tooltip = "Tümünü göster"
            };
            more.AddToClassList("inventory-more-badge");
            if (TableArt.TitleFont != null) more.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            return more;
        }
    }
}
