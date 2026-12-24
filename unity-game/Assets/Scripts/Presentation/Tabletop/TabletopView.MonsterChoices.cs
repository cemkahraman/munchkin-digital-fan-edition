using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;
using UnityEngine.UIElements;
namespace Munchkin.Presentation.Tabletop
{
    public sealed partial class TabletopView
    {
        private void OpenLawyersChoice(ClientMatchState state)
        {
            _inventoryCards = null; _inspected = null;
            _hover.style.display = DisplayStyle.None;
            _detail.Clear();
            var page = new VisualElement { name = "lawyers-choice" };
            page.AddToClassList("detail-page");
            page.Add(new Label("Avukatlar: savaşmadan geç veya iki Hazine kartını yenile."));
            var selected = new HashSet<CardInstanceId>();
            page.Add(new Button(() =>
            {
                _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility,
                    value: (int)ClassAbilityKind.MonsterSpecialAction));
                CloseDetail();
            }) { name = "lawyers-pass", text = "Savaşmadan geç (ödül yok)" });
            var confirm = new Button(() =>
            {
                if (selected.Count != 2) return;
                var cards = selected.ToArray();
                _commands.TrySend(new MatchCommand(MatchCommandKind.UseClassAbility, cards[0], cards[1],
                    value: (int)ClassAbilityKind.MonsterSpecialAction));
                CloseDetail();
            }) { name = "lawyers-exchange", text = "Seçilen iki Hazineyi yenile" };
            confirm.SetEnabled(false);
            var scroll = new ScrollView();
            foreach (var card in state.View.Cards.Where(c => c.OwnerId == state.View.Viewer &&
                c.Zone == CardZone.InHand && c.DeckType == CardDeckType.Treasure))
            {
                var id = card.Id;
                var toggle = new Toggle(_definition(card)?.TitleTr ?? card.CardId) { name = "lawyers-select-" + id.Value };
                toggle.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue) selected.Add(id); else selected.Remove(id);
                    confirm.SetEnabled(selected.Count == 2);
                });
                scroll.Add(toggle);
            }
            page.Add(scroll); page.Add(confirm);
            page.Add(new Button(CloseDetail) { name = "lawyers-cancel", text = "İptal" });
            page.Query<Button>().ForEach(button => StyleTableButton(button, "btn_Default_Gold_Large", lightText: false));
            _detail.Add(page); _detail.style.display = DisplayStyle.Flex;
        }
    }
}
