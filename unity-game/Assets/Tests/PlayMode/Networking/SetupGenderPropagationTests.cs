using System.Collections;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Lobby;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Munchkin.Tests.PlayMode.Networking
{
    public sealed class SetupGenderPropagationTests
    {
        private sealed class Strings : ILocalizationService { public string Get(string key) => key; }

        private static void Submit(VisualElement root, string name)
        {
            var button = root.Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            using var evt = NavigationSubmitEvent.GetPooled();
            evt.target = button;
            button.SendEvent(evt);
        }

        [UnityTest]
        public IEnumerator EachConfiguredSeatGenderReachesTheGameCreationCallback()
        {
            var host = new GameObject("Setup genders");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = host.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                int[] received = null;
                int human = 0;
                var menu = new FrontMenuView(root, new Strings(), () => { },
                    (name, gender, avatars, expansion, difficulty, genders) =>
                    { human = gender; received = genders; return true; });
                menu.ShowHome();
                Submit(root, "local_game");
                Submit(root, "gender-seat-0");
                Submit(root, "gender-seat-1");
                Submit(root, "gender-seat-2");
                Submit(root, "start_local");
                Assert.That(human, Is.EqualTo(2));
                Assert.That(received, Is.EqualTo(new[] { 2, 1, 2, 2 }));
            }
            finally { Object.Destroy(host); Object.Destroy(panel); }
            yield return null;
        }
    }
}
