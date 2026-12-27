using System;
using System.Linq;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Artwork;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Tabletop
{
    public sealed partial class TabletopView
    {
        private VisualElement _liveTradeOverlay;
        private string _liveTradeFingerprint;
        private int _liveTradeSessionId;
        private long _liveTradeReceiptMarker;
        private bool _tradeReceiptOpen, _tradePickerOpen, _tradeDraftDirty;
        private readonly HashSet<CardInstanceId> _tradeDraft = new HashSet<CardInstanceId>();

        private void EnsureLiveTradeOverlay()
        {
            if (_liveTradeOverlay != null) return;
            _liveTradeOverlay = new VisualElement { name = "live-trade-overlay" };
            _liveTradeOverlay.style.position = Position.Absolute;
            _liveTradeOverlay.style.left = 0; _liveTradeOverlay.style.right = 0;
            _liveTradeOverlay.style.top = 0; _liveTradeOverlay.style.bottom = 0;
            _liveTradeOverlay.style.paddingLeft = 36; _liveTradeOverlay.style.paddingRight = 36;
            _liveTradeOverlay.style.paddingTop = 24; _liveTradeOverlay.style.paddingBottom = 24;
            _liveTradeOverlay.style.backgroundColor = new Color(0.025f, 0.02f, 0.015f, 0.97f);
            _liveTradeOverlay.style.display = DisplayStyle.None;
            _mount.Add(_liveTradeOverlay);
        }

        private static bool IsLiveTradePhase(TurnPhase phase) => phase is TurnPhase.StartOfTurnPrep or
            TurnPhase.KickOpenTheDoor or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate or
            TurnPhase.Charity or TurnPhase.TurnEndAutosave;

        private void OpenLiveTradePicker()
        {
            if (_state == null || !IsLiveTradePhase(_state.Phase)) return;
            if (_state.TradeSession != null) { RenderLiveTradePage(_state, true); return; }
            EnsureLiveTradeOverlay();
            _tradePickerOpen = true; _tradeReceiptOpen = false;
            _hover.style.display = DisplayStyle.None;
            _liveTradeOverlay.Clear();
            _liveTradeOverlay.Add(TradeHeading("Kiminle takas yapmak istiyorsun?", 26));
            _liveTradeOverlay.Add(new Label("İki oyuncu kendi kartlarını seçer. Eldeki bütün kartlar ve uygun masa eşyaları kullanılabilir."));
            var list = new ScrollView(); list.style.flexGrow = 1;
            foreach (var seat in _state.Seats.Where(s => s.Id != _state.View.Viewer && !s.Dead))
            {
                var target = seat.Id;
                list.Add(TradeButton("trade-invite-" + target.Value, seat.Name + (seat.IsBot ? " · Bot" : ""), () =>
                {
                    if (_commands.TrySend(new MatchCommand(MatchCommandKind.BeginTrade, target: target)))
                    {
                        _liveTradeFingerprint = null;
                    }
                }));
            }
            _liveTradeOverlay.Add(list);
            _liveTradeOverlay.Add(TradeButton("trade-picker-close", "Geri", CloseLiveTradeScreen));
            _liveTradeOverlay.style.display = DisplayStyle.Flex;
            _liveTradeOverlay.BringToFront();
        }

        private void UpdateLiveTradeUi(ClientMatchState state)
        {
            if (state == null) return;
            if (state.TradeSession != null)
            {
                _tradePickerOpen = false; _tradeReceiptOpen = false;
                if (_liveTradeSessionId != state.TradeSession.Id)
                {
                    _liveTradeSessionId = state.TradeSession.Id;
                    _liveTradeReceiptMarker = state.TradeDeliveries.Count == 0 ? 0 : state.TradeDeliveries.Max(d => d.Id);
                    _tradeDraftDirty = false; _tradeDraft.Clear();
                    _liveTradeFingerprint = null;
                }
                RenderLiveTradePage(state);
                return;
            }
            if (_liveTradeSessionId != 0)
            {
                _liveTradeSessionId = 0; _tradeDraft.Clear(); _tradeDraftDirty = false;
                _tradeReceiptOpen = state.TradeDeliveries.Any(d => d.Id > _liveTradeReceiptMarker);
                _liveTradeFingerprint = null;
                if (!_tradeReceiptOpen) CloseLiveTradeScreen();
            }
            if (_tradeReceiptOpen) RenderTradeReceipts(state);
            else if (!_tradePickerOpen && _liveTradeOverlay != null)
                _liveTradeOverlay.style.display = DisplayStyle.None;
        }

        private bool IsAvailableForLiveTrade(VisibleCard card, ClientMatchState state)
        {
            if (card.OwnerId != state.View.Viewer || state.TradeDeliveries.Any(d =>
                d.Status == TradeDeliveryStatus.Pending && d.Card.Id == card.Id)) return false;
            if (card.Zone == CardZone.InHand) return true;
            if (card.Zone is not (CardZone.Equipped or CardZone.InBackpack) || card.Cursed) return false;
            var def = _definition(card);
            return def?.Category == CardCategory.Equipment || def?.SpecialHandlerId == "hireling" ||
                def?.CardId == "base_really_impressive_title";
        }

        private void RenderLiveTradePage(ClientMatchState state, bool force = false)
        {
            var session = state.TradeSession;
            if (session == null) return;
            var ownOffer = state.View.Viewer == session.From ? session.FromCards : session.ToCards;
            var available = state.View.Cards.Where(c => IsAvailableForLiveTrade(c, state)).ToArray();
            if (!_tradeDraftDirty)
            {
                _tradeDraft.Clear(); foreach (var card in ownOffer) _tradeDraft.Add(card.Id);
            }
            _tradeDraft.RemoveWhere(id => !available.Any(c => c.Id == id));
            string fingerprint = session.Id + "/" + session.Revision + "/" + session.FromConfirmed + "/" +
                session.ToConfirmed + "/" + session.Notice + "/" + _tradeDraftDirty + "/" +
                string.Join(",", _tradeDraft.OrderBy(id => id.Value).Select(id => id.Value)) + "/" +
                string.Join(",", available.Select(c => c.Id.Value + ":" + c.Zone));
            if (!force && fingerprint == _liveTradeFingerprint) return;
            _liveTradeFingerprint = fingerprint;
            EnsureLiveTradeOverlay();
            _liveTradeOverlay.Clear(); _hover.style.display = DisplayStyle.None;
            _liveTradeOverlay.Add(TradeHeading("Karşılıklı takas", 28));
            _liveTradeOverlay.Add(new Label(session.Notice) { name = "trade-notice", enableRichText = false });
            var guidance = new Label("Anlaşma şimdi onaylanır; her oyuncu kendi turunda teslim eder. Bekleyen kart çalınabilir veya lanetle kaybolabilir.")
            { enableRichText = false };
            guidance.style.whiteSpace = WhiteSpace.Normal;
            guidance.style.color = new Color(1f, .84f, .4f);
            _liveTradeOverlay.Add(guidance);

            var columns = new VisualElement(); columns.style.flexDirection = FlexDirection.Row;
            columns.style.flexGrow = 1; columns.style.minHeight = 0;
            columns.Add(BuildTradeColumn(state, session.From, session.FromCards, available, session.FromConfirmed));
            columns.Add(BuildTradeColumn(state, session.To, session.ToCards, available, session.ToConfirmed));
            _liveTradeOverlay.Add(columns);

            var footer = new VisualElement(); footer.style.flexDirection = FlexDirection.Row;
            footer.style.flexWrap = Wrap.Wrap; footer.style.marginTop = 8;
            var update = TradeButton("trade-update-offer", "Seçtiğim kartları teklif et", () =>
            {
                if (_commands.TrySend(new MatchCommand(MatchCommandKind.UpdateTradeOffer, value: session.Revision,
                    cards: _tradeDraft.OrderBy(id => id.Value).Select(id => new MatchCardSelection(id)))))
                    _tradeDraftDirty = false;
            });
            update.SetEnabled(_tradeDraftDirty && _tradeDraft.Count <= 24);
            footer.Add(update);
            bool alreadyConfirmed = state.View.Viewer == session.From ? session.FromConfirmed : session.ToConfirmed;
            var confirm = TradeButton("trade-confirm", alreadyConfirmed ? "Onayladın — Karşı taraf bekleniyor" : "Bu teklifi kabul et", () =>
                _commands.TrySend(new MatchCommand(MatchCommandKind.ConfirmTrade, value: session.Revision)));
            confirm.SetEnabled(!_tradeDraftDirty && !alreadyConfirmed && session.FromCards.Count + session.ToCards.Count > 0);
            footer.Add(confirm);
            footer.Add(TradeButton("trade-reject", "Teklifi reddet · Görüşmeye devam et", () =>
            {
                _tradeDraftDirty = false;
                _commands.TrySend(new MatchCommand(MatchCommandKind.RejectTrade, value: session.Revision));
            }));
            footer.Add(TradeButton("trade-cancel", "Görüşmeyi kapat", () =>
            {
                if (_commands.TrySend(new MatchCommand(MatchCommandKind.CancelTrade))) CloseLiveTradeScreen();
            }));
            _liveTradeOverlay.Add(footer);
            _liveTradeOverlay.style.display = DisplayStyle.Flex;
            _liveTradeOverlay.BringToFront();
        }

        private VisualElement BuildTradeColumn(ClientMatchState state, PlayerId owner,
            IReadOnlyList<VisibleCard> offer, VisibleCard[] available, bool confirmed)
        {
            var panel = new VisualElement(); panel.style.flexGrow = 1; panel.style.flexBasis = 0;
            panel.style.marginLeft = 8; panel.style.marginRight = 8;
            panel.style.paddingLeft = 14; panel.style.paddingRight = 14; panel.style.paddingTop = 10; panel.style.paddingBottom = 10;
            panel.style.backgroundColor = new Color(.20f, .31f, .34f, .98f);
            panel.style.borderTopWidth = panel.style.borderBottomWidth = panel.style.borderLeftWidth = panel.style.borderRightWidth = 2;
            panel.style.borderTopColor = panel.style.borderBottomColor = panel.style.borderLeftColor = panel.style.borderRightColor = new Color(.68f, .52f, .26f);
            var seat = state.Seats.First(s => s.Id == owner);
            bool own = owner == state.View.Viewer;
            var portrait = TableArt.Avatar(seat.Avatar); portrait.style.width = 60; portrait.style.height = 60;
            panel.Add(portrait);
            panel.Add(TradeHeading(seat.Name + (own ? " · Sen" : "") + (confirmed ? " · Onayladı" : ""), 21));
            panel.Add(new Label(own ? "Elin + kuşanılmış + çanta · Sunmak istediklerini seç" :
                "Karşı tarafın seçerek sunduğu kartlar · Gizli elinin kalanı gösterilmez") { enableRichText = false });
            var scroll = new ScrollView(); scroll.style.flexGrow = 1; scroll.style.minHeight = 140;
            scroll.contentContainer.style.flexDirection = FlexDirection.Row;
            scroll.contentContainer.style.flexWrap = Wrap.Wrap;
            scroll.contentContainer.style.justifyContent = Justify.FlexStart;
            if (own)
            {
                foreach (var card in available)
                {
                    var id = card.Id;
                    bool selected = _tradeDraft.Contains(id);
                    var cardTile = BuildTradeCardTile(card, selected, interactive: true, onToggle: () =>
                    {
                        if (_tradeDraft.Contains(id)) _tradeDraft.Remove(id);
                        else _tradeDraft.Add(id);
                        _tradeDraftDirty = true;
                        RenderLiveTradePage(_state, true);
                    });
                    scroll.Add(cardTile);
                }
                if (available.Length == 0) scroll.Add(new Label("Sunulabilecek kart yok."));
            }
            else
            {
                foreach (var card in offer)
                    scroll.Add(BuildTradeCardTile(card, selected: true, interactive: false, onToggle: null));
                if (offer.Count == 0) scroll.Add(new Label("Henüz kart sunmadı."));
            }
            panel.Add(scroll);
            var offered = own && _tradeDraftDirty ? available.Where(c => _tradeDraft.Contains(c.Id)).ToArray() : offer.ToArray();
            panel.Add(TradeHeading("Verilecek kartlar · " + offered.Length, 17));
            var give = new Label(offered.Length == 0 ? "—" : string.Join(", ", offered.Select(CardTradeTitle))) { enableRichText = false };
            give.style.whiteSpace = WhiteSpace.Normal; panel.Add(give);
            var receives = owner == state.TradeSession.From ? state.TradeSession.ToCards : state.TradeSession.FromCards;
            panel.Add(TradeHeading("Alınacak kartlar · " + receives.Count, 17));
            var get = new Label(receives.Count == 0 ? "—" : string.Join(", ", receives.Select(CardTradeTitle))) { enableRichText = false };
            get.style.whiteSpace = WhiteSpace.Normal; panel.Add(get);
            return panel;
        }

        private VisualElement BuildTradeCardTile(VisibleCard card, bool selected, bool interactive, Action onToggle)
        {
            var def = _definition(card);
            var wrapper = new VisualElement { name = "trade-card-" + card.Id.Value };
            wrapper.style.width = 172;
            wrapper.style.marginLeft = 5;
            wrapper.style.marginRight = 5;
            wrapper.style.marginTop = 5;
            wrapper.style.marginBottom = 8;
            wrapper.style.alignItems = Align.Center;

            var frame = new VisualElement();
            frame.style.width = 166;
            frame.style.height = 248;
            var frameTex = TableArt.CardFrame(def);
            if (frameTex != null) frame.style.backgroundImage = new StyleBackground(frameTex);
            frame.style.paddingLeft = 10;
            frame.style.paddingRight = 10;
            frame.style.paddingTop = 10;
            frame.style.paddingBottom = 8;
            frame.style.flexDirection = FlexDirection.Column;
            frame.style.justifyContent = Justify.SpaceBetween;
            frame.style.alignItems = Align.Center;
            frame.style.borderTopWidth = frame.style.borderBottomWidth = frame.style.borderLeftWidth = frame.style.borderRightWidth = selected ? 3 : 1;
            Color borderColor = selected ? new Color(1f, 0.84f, 0.25f) : new Color(0.45f, 0.36f, 0.22f, 0.8f);
            frame.style.borderTopColor = frame.style.borderBottomColor = frame.style.borderLeftColor = frame.style.borderRightColor = borderColor;
            string restrictions = UsageRestrictionsText(def);
            frame.tooltip = (def?.TitleTr ?? card.CardId) + "\n" + (def?.DescriptionTr ?? "") +
                (restrictions.Length > 0 ? "\n" + restrictions : "");
            PopulatePhysicalCard(frame, def, card.CardId, 11f, 9f, 8.5f);
            frame.RegisterCallback<PointerEnterEvent>(_ => { ShowHover(card); _hover.BringToFront(); });
            frame.RegisterCallback<PointerLeaveEvent>(_ => _hover.style.display = DisplayStyle.None);
            if (interactive && onToggle != null)
            {
                frame.RegisterCallback<ClickEvent>(_ => onToggle());
                var pick = new Toggle { name = "trade-pick-" + card.Id.Value, value = selected };
                pick.style.marginTop = 2;
                pick.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue != selected) onToggle();
                });
                wrapper.Add(frame);
                string zone = card.Zone == CardZone.InHand ? "El" : card.Zone == CardZone.Equipped ? "Kuşanılmış" : "Çanta";
                var footer = new VisualElement();
                footer.style.flexDirection = FlexDirection.Row;
                footer.style.alignItems = Align.Center;
                footer.Add(pick);
                var zoneLbl = new Label((selected ? "✓ Teklifte · " : "") + zone) { enableRichText = false };
                zoneLbl.style.fontSize = 11;
                zoneLbl.style.color = selected ? new Color(1f, 0.88f, 0.4f) : new Color(0.85f, 0.85f, 0.85f);
                footer.Add(zoneLbl);
                wrapper.Add(footer);
            }
            else
            {
                wrapper.Add(frame);
                string zone = card.Zone == CardZone.InHand ? "El" : card.Zone == CardZone.Equipped ? "Kuşanılmış" : "Çanta";
                var zoneLbl = new Label(zone) { enableRichText = false };
                zoneLbl.style.fontSize = 11;
                zoneLbl.style.color = new Color(0.9f, 0.84f, 0.65f);
                zoneLbl.style.marginTop = 2;
                wrapper.Add(zoneLbl);
            }
            return wrapper;
        }

        private VisualElement BuildTradeCardRow(VisibleCard card) =>
            BuildTradeCardTile(card, selected: false, interactive: false, onToggle: null);

        private string CardTradeTitle(VisibleCard card) => _definition(card)?.TitleTr ?? card.CardId;
        private static Label TradeHeading(string text, int size)
        {
            var label = new Label(text) { enableRichText = false };
            label.style.fontSize = size; label.style.color = new Color(1f, .9f, .62f);
            label.style.marginTop = 6; label.style.marginBottom = 6;
            if (TableArt.TitleFont != null) label.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            return label;
        }
        private Button TradeButton(string name, string text, Action click)
        {
            var button = new Button(() => { GameAudio.Play(SoundEffect.UiClick); click(); }) { name = name, text = text };
            button.style.minHeight = 38; button.style.marginLeft = 4; button.style.marginRight = 4;
            StyleTableButton(button, "btn_Default_Gold_Large"); return button;
        }

        private void AddLiveTradeDeliveryButton(ClientMatchState state)
        {
            if (state.TradeDeliveries.Count == 0) return;
            int waiting = state.TradeDeliveries.Count(d => d.Status == TradeDeliveryStatus.Pending);
            _actions.Add(TradeButton("trade-deliveries", "Takas teslimleri · Bekleyen " + waiting, () =>
            { _tradeReceiptOpen = true; _tradePickerOpen = false; _liveTradeFingerprint = null; RenderTradeReceipts(_state); }));
        }

        private void RenderTradeReceipts(ClientMatchState state)
        {
            string fingerprint = "receipts/" + string.Join(";", state.TradeDeliveries.Select(d => d.Id + ":" + d.Status + ":" + d.Notice));
            if (fingerprint == _liveTradeFingerprint) return;
            _liveTradeFingerprint = fingerprint; EnsureLiveTradeOverlay(); _liveTradeOverlay.Clear();
            _liveTradeOverlay.Add(TradeHeading("Takas anlaşmaları ve teslimler", 26));
            _liveTradeOverlay.Add(new Label("Teslimi beklenen kartların garantisi yoktur. Çalınan veya yok olan kartlar için önceki teslimler geri alınmaz.")
            { enableRichText = false });
            var scroll = new ScrollView(); scroll.style.flexGrow = 1;
            foreach (var delivery in state.TradeDeliveries.OrderByDescending(d => d.Id))
            {
                string from = state.Seats.First(s => s.Id == delivery.From).Name;
                string to = state.Seats.First(s => s.Id == delivery.To).Name;
                string status = delivery.Status == TradeDeliveryStatus.Pending ? "Sırası bekleniyor" :
                    delivery.Status == TradeDeliveryStatus.Delivered ? "Teslim edildi" : "Teslim edilemedi";
                var row = new VisualElement(); row.style.marginTop = 8; row.style.marginBottom = 8;
                row.Add(new Label(from + " → " + to + " · " + status) { enableRichText = false });
                row.Add(BuildTradeCardRow(delivery.Card));
                row.Add(new Label(delivery.Notice) { enableRichText = false }); scroll.Add(row);
            }
            _liveTradeOverlay.Add(scroll);
            _liveTradeOverlay.Add(TradeButton("trade-receipts-close", "Masaya dön", CloseLiveTradeScreen));
            _liveTradeOverlay.style.display = DisplayStyle.Flex; _liveTradeOverlay.BringToFront();
        }

        private void ResetLiveTradeUi()
        {
            CloseLiveTradeScreen();
            _liveTradeSessionId = 0;
            _liveTradeReceiptMarker = 0;
            _tradeDraftDirty = false;
            _tradeDraft.Clear();
            _liveTradeOverlay?.RemoveFromHierarchy();
            _liveTradeOverlay = null;
        }

        private void CloseLiveTradeScreen()
        {
            _tradePickerOpen = false; _tradeReceiptOpen = false;
            _liveTradeFingerprint = null;
            if (_liveTradeOverlay != null) _liveTradeOverlay.style.display = DisplayStyle.None;
        }
    }
}
