using System.Collections;
using System.Linq;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Tests.PlayMode.Networking
{
    public sealed class TransportSessionConnectorTests
    {
        [UnityTest]
        public IEnumerator SavedLobbyAttachesVisibleUiToPanel()
        {
            yield return SceneManager.LoadSceneAsync("NetworkLobby", LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByName("NetworkLobby");
            try
            {
                yield return null;
                yield return null;
                var document = scene.GetRootGameObjects().Select(root => root.GetComponent<UIDocument>())
                    .Single(item => item != null);
                Assert.That(document.panelSettings, Is.Not.Null);
                Assert.That(document.rootVisualElement.panel, Is.Not.Null);
                Assert.That(document.rootVisualElement.Query<Button>().ToList().Count, Is.GreaterThanOrEqualTo(7));
                Assert.That(document.rootVisualElement.resolvedStyle.width, Is.GreaterThan(0));
                var root = document.rootVisualElement;
                Assert.That(root.Q("home").Query<Button>().ToList().Count, Is.GreaterThanOrEqualTo(5));
                Assert.That(root.Q<Button>("local_game"), Is.Not.Null);
                Assert.That(root.Q<Button>("online_game"), Is.Not.Null);
                Assert.That(root.Q<Button>("quit_game"), Is.Not.Null);
                using (var menu = NavigationSubmitEvent.GetPooled())
                {
                    menu.target = root.Q<Button>("online_game");
                    root.Q<Button>("online_game").SendEvent(menu);
                }
                yield return null;
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    root.Q<Button>("host").Focus();
                    submit.target = root.Q<Button>("host");
                    root.Q<Button>("host").SendEvent(submit);
                }
                yield return null;
                yield return null;
                Assert.That(root.Q<Button>("host").enabledInHierarchy, Is.False);
                root.Q<TextField>("player-name").value = "Deneme";
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = root.Q<Button>("save_profile");
                    root.Q<Button>("save_profile").SendEvent(submit);
                }
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = root.Q<Button>("ready");
                    root.Q<Button>("ready").SendEvent(submit);
                }
                yield return null;
                yield return null;
                Assert.That(root.Query<Label>().ToList().Any(label => label.text.Contains("Deneme")), Is.True);
                var connector = scene.GetRootGameObjects().SelectMany(item => item.GetComponents<MonoBehaviour>())
                    .OfType<ITransportSessionConnector>().Single();
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    var leave = root.Q<Button>("disconnect");
                    submit.target = leave;
                    leave.SendEvent(submit);
                }
                int frames = 0;
                while (connector.IsBusy && frames++ < 120)
                    yield return null;
                Assert.That(connector.IsBusy, Is.False);
                Assert.That(root.Q<Button>("host").enabledInHierarchy, Is.True);
            }
            finally
            {
                if (scene.isLoaded)
                    SceneManager.UnloadSceneAsync(scene);
            }
            yield return null;
        }
        [TestCase("127.0.0.1", 7777, true)]
        [TestCase("0.0.0.0", 7777, true)]
        [TestCase("192.168.1.20", 65535, true)]
        [TestCase("127.0.0.1", 0, false)]
        [TestCase("", 7777, false)]
        [TestCase("localhost", 7777, false)]
        [TestCase("::1", 7777, false)]
        [TestCase("300.0.0.1", 7777, false)]
        public void DirectEndpointValidatesIpv4AndPort(string address, int port, bool valid) =>
            Assert.That(TransportSessionConnector.IsValidEndpoint(address, (ushort)port), Is.EqualTo(valid));

        // IEnumerator is the Unity test runner protocol. Runtime code uses Awaitable.
        [UnityTest]
        public IEnumerator DirectHostCanStopAndStartWithFreshTransport()
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var session = new GameObject("Transport lifecycle test");
                var manager = session.AddComponent<NetworkManager>();
                var transport = session.AddComponent<UnityTransport>();
                manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false };
                var connector = new TransportSessionConnector(manager);
                try
                {
                    Assert.That(connector.StartClientDirectIp("0.0.0.0", 17779), Is.False);
                    Assert.That(connector.StartHostDirectIp("127.0.0.1", 0), Is.False);
                    Assert.That(connector.StartHostDirectIp("127.0.0.1", 17779), Is.True);
                    Assert.That(connector.StartHostDirectIp("127.0.0.1", 17779), Is.False);
                    Assert.That(connector.IsBusy, Is.True);
                    Assert.That(connector.IsHost, Is.True);
                }
                finally { connector.Disconnect(); }
                int frames = 0;
                while (manager.ShutdownInProgress && frames++ < 120)
                    yield return null;
                Assert.That(manager.ShutdownInProgress, Is.False);
                Object.Destroy(session);
                yield return null;
            }
        }
    }
}
