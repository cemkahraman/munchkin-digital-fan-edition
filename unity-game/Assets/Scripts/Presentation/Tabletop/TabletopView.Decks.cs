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
        private VisualElement _deckOverlay;
        private string _mapFingerprint;
        private readonly List<VisibleCard> _mapDraft = new List<VisibleCard>();
        private CardInstanceId? _dowsingCard;
        private CardDeckType _dowsingDeck = CardDeckType.Door;
        private string _dowsingFingerprint;

        private void EnsureDeckOverlay()
        {
            if (_deckOverlay != null) return;
            _deckOverlay = new VisualElement { name = "deck-choice-overlay" };
            var style = _deckOverlay.style;
            style.position = Position.Absolute;
            style.left = 20; style.right = 20; style.top = 30; style.bottom = 30;
            style.paddingLeft = style.paddingRight = 24;
            style.paddingTop = style.paddingBottom = 18;
            style.backgroundColor = new Color(.07f, .045f, .025f, .99f);
            style.display = DisplayStyle.None;
            _mount.Add(_deckOverlay);
        }

        private void ResetDeckDecisions()
        {
            _mapFingerprint = null;
            _dowsingFingerprint = null;
            _dowsingCard = null;
            _mapDraft.Clear();
            _deckOverlay?.Clear();
            if (_deckOverlay != null) _deckOverlay.style.display = DisplayStyle.None;
        }

        private void AddMapAction(VisualElement actions, VisibleCard card, CardDefinition def, ClientMatchState state, bool ownTurn)
        {
            if (ownTurn && card.Zone == CardZone.InHand && def?.SpecialHandlerId == "find_a_map_peek_reorder_3" &&
                state.Phase is (TurnPhase.StartOfTurnPrep or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate))
                actions.Add(DeckButton("special-find-map", "Haritayla sıradaki Kapı kartlarını düzenle", () =>
                {
                    if (_commands.TrySend(new MatchCommand(MatchCommandKind.OpenMapPreview, card.Id))) CloseDetail();
                }));
        }

        private void RenderDeckDecisions(ClientMatchState state)
        {
            var map = state.View.Cards.FirstOrDefault(c => c.OwnerId == state.View.Viewer && c.Zone == CardZone.Resolving &&
                _definition(c)?.SpecialHandlerId == "find_a_map_peek_reorder_3");
            if (map.Id.Value != 0)
            {
                string fingerprint = map.Id.Value + "/" + string.Join(",", state.View.PrivateDoorPeek.Select(c => c.Id.Value)) +
                    "/" + (_mount.resolvedStyle.height > 0 && _mount.resolvedStyle.height < 850 ? "compact" : "large");
                if (_mapFingerprint == fingerprint) return;
                _mapFingerprint = fingerprint;
                _dowsingCard = null;
                _mapDraft.Clear();
                _mapDraft.AddRange(state.View.PrivateDoorPeek);
                RenderMapDraft();
                return;
            }
            if (_mapFingerprint != null)
            {
                _mapFingerprint = null;
                if (_deckOverlay != null) _deckOverlay.style.display = DisplayStyle.None;
            }
            if (_dowsingCard.HasValue)
            {
                if (!state.View.Cards.Any(c => c.Id == _dowsingCard.Value && c.Zone == CardZone.InHand && c.OwnerId == state.View.Viewer))
                { ResetDeckDecisions(); return; }
                string fingerprint = string.Join(",", state.View.Cards.Where(c => c.Zone == CardZone.InDiscard).Select(c => c.Id.Value));
                if (fingerprint != _dowsingFingerprint) RenderDowsingBrowser();
            }
        }

        private void RenderMapDraft()
        {
            EnsureDeckOverlay();
            _deckOverlay.Clear();
            _deckOverlay.style.display = DisplayStyle.Flex;
            _deckOverlay.Add(DeckLabel("T.C. Zindan Yolları Haritası · Gizli Kapı sırası", 24));
            _deckOverlay.Add(DeckLabel("1 numaralı kart önce çekilir. Harita kullanıldı; vazgeçersen mevcut deste sırası korunur.", 16));
            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;
            var columns = new VisualElement { name = "map-card-columns" };
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.justifyContent = Justify.Center;
            columns.style.alignItems = Align.FlexStart;
            columns.style.flexWrap = Wrap.NoWrap;
            scroll.Add(columns);
            bool compact = _mount.resolvedStyle.height > 0 && _mount.resolvedStyle.height < 850;
            if (_mapDraft.Count == 0) columns.Add(DeckLabel("Kapı destesinde önizlenecek kart yok.", 18));
            for (int i = 0; i < _mapDraft.Count; i++)
            {
                int index = i;
                var card = _mapDraft[i];
                var row = new VisualElement { name = "map-order-" + card.Id.Value };
                row.style.paddingTop = row.style.paddingBottom = 6;
                row.style.marginLeft = row.style.marginRight = 12;
                row.style.width = Length.Percent(30);
                row.style.maxWidth = compact ? 270 : 340;
                row.style.alignItems = Align.Center;
                row.Add(DeckLabel((i + 1) + ". çekilecek kart", 18));
                var definition = _definition(card);
                var face = new VisualElement { name = "map-face-" + card.Id.Value,
                    tooltip = DeckCardDescription(card) };
                face.AddToClassList("card-face");
                face.style.width = compact ? 220 : 280;
                face.style.height = compact ? 334 : 425;
                face.style.flexShrink = 0;
                var frame = TableArt.CardFrame(definition);
                if (frame != null) face.style.backgroundImage = new StyleBackground(frame);
                PopulatePhysicalCard(face, definition, card.CardId, compact ? 14 : 18, compact ? 11 : 13, compact ? 11 : 13);
                row.Add(face);
                var controls = new VisualElement();
                controls.style.flexDirection = FlexDirection.Row;
                controls.style.justifyContent = Justify.Center;
                controls.style.marginTop = 6;
                var up = DeckButton("map-up-" + card.Id.Value, "↑ Önce", () => MoveMapDraft(index, -1));
                up.SetEnabled(i > 0);
                var down = DeckButton("map-down-" + card.Id.Value, "↓ Sonra", () => MoveMapDraft(index, 1));
                down.SetEnabled(i + 1 < _mapDraft.Count);
                controls.Add(up); controls.Add(down); row.Add(controls); columns.Add(row);
            }
            _deckOverlay.Add(scroll);
            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.Center;
            footer.style.flexShrink = 0;
            footer.Add(DeckButton("map-confirm", "Bu sırayı onayla", () => _commands.TrySend(new MatchCommand(MatchCommandKind.ApplyMapOrder,
                cards: _mapDraft.Select(c => new MatchCardSelection(c.Id)))), positive: true));
            footer.Add(DeckButton("map-cancel", "Vazgeç · mevcut sırayı koru", () => _commands.TrySend(new MatchCommand(MatchCommandKind.CancelMapOrder))));
            _deckOverlay.Add(footer);
            _deckOverlay.BringToFront();
        }

        private void MoveMapDraft(int index, int delta)
        {
            int target = index + delta;
            if (target < 0 || target >= _mapDraft.Count) return;
            var card = _mapDraft[index];
            _mapDraft[index] = _mapDraft[target];
            _mapDraft[target] = card;
            RenderMapDraft();
        }

        private string DeckCardDescription(VisibleCard card)
        {
            var def = _definition(card);
            return def == null ? card.CardId : def.TitleTr + "\n" + def.DescriptionTr;
        }

        private static Label DeckLabel(string text, int size)
        {
            var label = new Label(text) { enableRichText = false };
            label.style.fontSize = size;
            label.style.color = new Color(1, .91f, .72f);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginBottom = 8;
            label.style.flexShrink = 0;
            return label;
        }

        private static Button DeckButton(string name, string text, System.Action action, bool positive = false)
        {
            var button = new Button(action) { name = name, text = text };
            StyleTableButton(button, positive ? "btn_Default_Green_Large" : "btn_Default_Gold_Large", lightText: positive);
            button.style.fontSize = 16;
            button.style.minHeight = 40;
            button.style.whiteSpace = WhiteSpace.Normal;
            button.style.flexShrink = 0;
            button.style.paddingLeft = button.style.paddingRight = 18;
            button.style.marginTop = button.style.marginBottom = 4;
            return button;
        }

        private void OpenWandOfDowsingModal(VisibleCard wandCard)
        {
            if (_state == null) return;
            CloseDetail();
            _dowsingCard = wandCard.Id;
            _dowsingDeck = CardDeckType.Door;
            RenderDowsingBrowser();
        }

        private void RenderDowsingBrowser()
        {
            if (_state == null || !_dowsingCard.HasValue) return;
            EnsureDeckOverlay();
            _deckOverlay.Clear();
            _deckOverlay.style.display = DisplayStyle.Flex;
            _hover.style.display = DisplayStyle.None;
            _deckOverlay.Add(DeckLabel("Su Bulma Değneği · Iskartadan bir kart seç", 24));
            _deckOverlay.Add(DeckLabel("İki ıskartayı da inceleyebilirsin. Seçimi onaylayana kadar Değnek harcanmaz.", 16));
            var discarded = _state.View.Cards.Where(c => c.Zone == CardZone.InDiscard && c.Id != _dowsingCard.Value).ToArray();
            _dowsingFingerprint = string.Join(",", discarded.Select(c => c.Id.Value));
            var tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            foreach (var type in new[] { CardDeckType.Door, CardDeckType.Treasure })
            {
                var selectedType = type;
                var tab = DeckButton(type == CardDeckType.Door ? "dowsing-door-tab" : "dowsing-treasure-tab",
                    (type == CardDeckType.Door ? "Kapı" : "Hazine") + " (" + discarded.Count(c => c.DeckType == type) + ")",
                    () => { _dowsingDeck = selectedType; RenderDowsingBrowser(); });
                tab.SetEnabled(type != _dowsingDeck);
                tabs.Add(tab);
            }
            _deckOverlay.Add(tabs);
            var scroll = new ScrollView { name = "dowsing-discard-scroll" };
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;
            var cards = discarded.Where(c => c.DeckType == _dowsingDeck).ToArray();
            if (cards.Length == 0) scroll.Add(DeckLabel("Bu ıskarta destesi boş.", 18));
            foreach (var card in cards)
            {
                var target = card.Id;
                var button = DeckButton("wand-pick-" + target.Value, DeckCardDescription(card), () =>
                {
                    if (_commands.TrySend(new MatchCommand(MatchCommandKind.PlaySpecialCard, _dowsingCard.Value, target)))
                        ResetDeckDecisions();
                });
                button.style.whiteSpace = WhiteSpace.Normal;
                button.style.minHeight = 80;
                button.style.unityTextAlign = TextAnchor.MiddleLeft;
                button.style.paddingTop = button.style.paddingBottom = 12;
                scroll.Add(button);
            }
            _deckOverlay.Add(scroll);
            var cancel = DeckButton("dowsing-cancel", "İptal · Değneği kullanma", ResetDeckDecisions);
            cancel.style.alignSelf = Align.Center;
            _deckOverlay.Add(cancel);
            _deckOverlay.BringToFront();
        }
    }
}
