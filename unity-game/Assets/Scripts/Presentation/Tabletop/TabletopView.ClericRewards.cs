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
        private VisualElement _clericRewardOverlay;
        private string _clericRewardFingerprint;

        private void ResetClericRewardUi()
        {
            _clericRewardFingerprint = null;
            _clericRewardOverlay?.Clear();
            if (_clericRewardOverlay != null) _clericRewardOverlay.style.display = DisplayStyle.None;
        }

        private void UpdateClericRewardUi(ClientMatchState state)
        {
            var pending = state.PendingTreasureDraw;
            if (pending == null) { ResetClericRewardUi(); return; }
            bool own = pending.Recipient == state.View.Viewer;
            string fingerprint = pending.Revision + "/" + pending.Recipient.Value + "/" + own;
            if (_clericRewardFingerprint == fingerprint) return;
            _clericRewardFingerprint = fingerprint;
            if (_clericRewardOverlay == null)
            {
                _clericRewardOverlay = new VisualElement { name = "cleric-reward-overlay" };
                _clericRewardOverlay.style.position = Position.Absolute;
                _mount.Add(_clericRewardOverlay);
            }
            var overlay = _clericRewardOverlay;
            overlay.Clear();
            overlay.style.display = DisplayStyle.Flex;
            overlay.style.left = own ? Length.Percent(12) : Length.Percent(45);
            overlay.style.right = 20;
            overlay.style.top = own ? 80 : 72;
            if (own) overlay.style.bottom = 50;
            else overlay.style.bottom = StyleKeyword.Auto;
            overlay.style.paddingLeft = overlay.style.paddingRight = 22;
            overlay.style.paddingTop = overlay.style.paddingBottom = 16;
            overlay.style.backgroundColor = new Color(.12f, .08f, .045f, .98f);
            overlay.style.borderTopWidth = overlay.style.borderBottomWidth = 2;
            overlay.style.borderLeftWidth = overlay.style.borderRightWidth = 2;
            overlay.style.borderTopColor = overlay.style.borderBottomColor = new Color(.8f, .65f, .3f);
            var actor = state.Seats.First(seat => seat.Id == pending.Recipient);
            overlay.Add(new Label(own ? "Keşiş · Açık Hazine Dirilişi" : actor.Name + " açık Hazine seçiyor.")
                { name = "cleric-reward-heading", enableRichText = false });
            overlay.Add(new Label("Kalan açık Hazine: " + pending.Remaining) { enableRichText = false });
            if (own)
            {
                overlay.Add(new Label("Normal çekebilir veya elinden bir kart atarak Hazine ıskartasının en üstündeki kartı alabilirsin.")
                    { enableRichText = false });
                if (pending.ResurrectCard.HasValue)
                    overlay.Add(new Label("Diriltilecek: " + (_definition(pending.ResurrectCard.Value)?.TitleTr ?? pending.ResurrectCard.Value.CardId))
                        { enableRichText = false, name = "cleric-reward-top" });
                var scroll = new ScrollView();
                scroll.style.flexGrow = 1;
                if (pending.CanResurrect)
                    foreach (var card in state.View.Cards.Where(card => card.OwnerId == state.View.Viewer && card.Zone == CardZone.InHand))
                    {
                        var id = card.Id;
                        var button = new Button(() => _commands.TrySend(new MatchCommand(MatchCommandKind.ResolveTreasureDraw,
                            id, value: pending.Revision)))
                        {
                            name = "cleric-pay-" + id.Value,
                            text = (_definition(card)?.TitleTr ?? card.CardId) + " kartını at ve dirilt"
                        };
                        StyleTableButton(button, "btn_Default_Gold_Large");
                        scroll.Add(button);
                    }
                overlay.Add(scroll);
                var normal = new Button(() => _commands.TrySend(new MatchCommand(MatchCommandKind.ResolveTreasureDraw,
                    value: pending.Revision))) { name = "cleric-normal-treasure", text = "Normal Hazine çek" };
                StyleTableButton(normal, "btn_Default_Green_Large");
                overlay.Add(normal);
            }
            overlay.BringToFront();
        }
    }
}
