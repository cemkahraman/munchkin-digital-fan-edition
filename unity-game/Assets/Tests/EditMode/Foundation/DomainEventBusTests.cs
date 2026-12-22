using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;
using UnityEditor.Compilation;
using UnityEngine;

namespace Munchkin.Tests.EditMode.Foundation
{
    public sealed class DomainEventBusTests
    {
        [Test]
        public void FoundationAsmdefs_EnforceAssemblyBoundaries()
        {
            Asmdef contracts = ReadAsmdef("Contracts");
            Asmdef data = ReadAsmdef("Data");
            Asmdef cards = ReadAsmdef("Cards");

            Assert.That(contracts.references, Is.Empty);
            Assert.That(data.references, Is.EqualTo(new[] { "Munchkin.Foundation.Contracts" }));
            Assert.That(cards.references, Is.EqualTo(new[] { "Munchkin.Foundation.Contracts" }));
            Assert.That(contracts.precompiledReferences, Is.Empty);
            Assert.That(data.precompiledReferences, Is.EqualTo(new[] { "Newtonsoft.Json.dll" }));
            Assert.That(cards.precompiledReferences, Is.Empty);

            var compiledAssemblies = CompilationPipeline.GetAssemblies(AssembliesType.Editor);
            string projectRoot = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            foreach (string module in new[] { "Contracts", "Data", "Cards" })
            {
                string name = "Munchkin.Foundation." + module;
                var assembly = compiledAssemblies.SingleOrDefault(candidate => candidate.name == name);
                Assert.That(assembly, Is.Not.Null, $"{name} is missing from Unity's compilation output.");
                string dllPath = Path.Combine(projectRoot, assembly.outputPath);
                Assert.That(File.Exists(dllPath), Is.True, $"Missing compiled assembly: {dllPath}");
            }

            string[] forbidden = typeof(DomainEventBus).Assembly.GetReferencedAssemblies()
                .Select(assembly => assembly.Name)
                .Where(name => name.StartsWith("UnityEngine", StringComparison.Ordinal) ||
                    name.StartsWith("UnityEditor", StringComparison.Ordinal) ||
                    name == "Newtonsoft.Json")
                .ToArray();
            Assert.That(forbidden, Is.Empty);
        }

        [Test]
        public void SeparateBuses_ReceiveOnlyTheirOwnEvents()
        {
            var first = new DomainEventBus();
            var second = new DomainEventBus();
            int firstCalls = 0;
            int secondCalls = 0;
            first.Subscribe((in int value) => firstCalls += value);
            second.Subscribe((in int value) => secondCalls += value);

            first.Publish(2);
            Assert.That(firstCalls, Is.EqualTo(2));
            Assert.That(secondCalls, Is.Zero);
        }

        [Test]
        public void Publish_DefersChangesUntilOutermostPublishFinishes()
        {
            var bus = new DomainEventBus();
            int originalCalls = 0;
            int newCalls = 0;
            var original = default(EventSubscription);
            original = bus.Subscribe((in int value) =>
            {
                originalCalls++;
                if (value != 0)
                    return;

                original.Dispose();
                bus.Subscribe((in int _) => newCalls++);
                bus.Publish(1);
            });

            bus.Publish(0);
            Assert.That(originalCalls, Is.EqualTo(2));
            Assert.That(newCalls, Is.Zero);

            bus.Publish(1);
            Assert.That(originalCalls, Is.EqualTo(2));
            Assert.That(newCalls, Is.EqualTo(1));
        }

        [Test]
        public void Publish_DefersCrossChannelChangesAndFlushesAfterHandlerThrows()
        {
            var bus = new DomainEventBus();
            int calls = 0;
            EventSubscription throwing = bus.Subscribe((in bool _) =>
            {
                bus.Subscribe((in int value) => calls += value);
                bus.Publish(2);
                throw new InvalidOperationException("Listener failed.");
            });

            Assert.Throws<InvalidOperationException>(() => bus.Publish(false));
            Assert.That(calls, Is.Zero);

            throwing.Dispose();
            bus.Publish(2);
            Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public void DisposingTokenCopies_DoesNotRemoveAnotherSubscription()
        {
            var bus = new DomainEventBus();
            int calls = 0;
            DomainEventHandler<int> handler = (in int _) => calls++;
            EventSubscription subscription = bus.Subscribe(handler);
            EventSubscription copy = subscription;

            subscription.Dispose();
            bus.Subscribe(handler);
            copy.Dispose();
            default(EventSubscription).Dispose();
            bus.Publish(0);

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void SubscribeThenDisposeDuringPublish_DoesNotLeaveAListener()
        {
            var bus = new DomainEventBus();
            int calls = 0;
            bus.Subscribe((in bool _) =>
            {
                EventSubscription pending = bus.Subscribe((in int value) => calls += value);
                pending.Dispose();
            });

            bus.Publish(false);
            bus.Publish(2);
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void Publish_WarmedDispatchStaysWithinAllocationAndTimeBudgets()
        {
            var bus = new DomainEventBus();
            int calls = 0;
            bus.Subscribe((in int value) => calls += value);

            int message = 1;
            const int warmupCount = 2000;
            const int publishCount = 20000;
            for (int index = 0; index < warmupCount; index++)
                bus.Publish(in message);

            _ = GC.GetAllocatedBytesForCurrentThread();
            _ = Stopwatch.GetTimestamp();

            long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int index = 0; index < publishCount; index++)
                bus.Publish(in message);
            long end = Stopwatch.GetTimestamp();
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;

            double millisecondsPerPublish = (end - start) * 1000.0 / Stopwatch.Frequency / publishCount;
            TestContext.WriteLine(
                $"{UnityEngine.Application.unityVersion} {UnityEngine.Application.platform}, 1 listener, {publishCount} warmed publishes: " +
                $"{allocatedBytes} B allocated, {millisecondsPerPublish:F6} ms/publish mean.");

            Assert.That(calls, Is.EqualTo(warmupCount + publishCount));
            Assert.That(allocatedBytes, Is.Zero);
            Assert.That(millisecondsPerPublish, Is.LessThanOrEqualTo(0.05));
        }

        private static Asmdef ReadAsmdef(string module)
        {
            string name = "Munchkin.Foundation." + module;
            string path = Path.Combine(UnityEngine.Application.dataPath, "Scripts", "Foundation", module, name + ".asmdef");
            Asmdef asmdef = JsonUtility.FromJson<Asmdef>(File.ReadAllText(path));
            Assert.That(asmdef.rootNamespace, Is.EqualTo(name));
            Assert.That(asmdef.noEngineReferences, Is.True);
            Assert.That(asmdef.overrideReferences, Is.True);
            Assert.That(asmdef.useGUIDs, Is.False);
            Assert.That(asmdef.references, Has.None.StartsWith("GUID:"));
            return asmdef;
        }

        [Serializable]
        private sealed class Asmdef
        {
            public string rootNamespace = null;
            public string[] references = null;
            public string[] precompiledReferences = null;
            public bool noEngineReferences = false;
            public bool overrideReferences = false;
            public bool useGUIDs = true;
        }
    }
}
