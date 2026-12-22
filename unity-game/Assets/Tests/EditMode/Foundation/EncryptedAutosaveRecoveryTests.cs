using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Munchkin.Application.Match;
using Munchkin.Core.Character;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Tests.EditMode.Match;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Foundation
{
    public sealed class EncryptedAutosaveRecoveryTests
    {
        private string _directory;
        private byte[] _material;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "MunchkinPC-Sprint003-tests-" + Guid.NewGuid().ToString("N"));
            _material = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
        }

        [TearDown]
        public void TearDown()
        {
            string path = Path.GetFullPath(_directory);
            string prefix = Path.Combine(Path.GetFullPath(Path.GetTempPath()), "MunchkinPC-Sprint003-tests-");
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && Directory.Exists(path))
                Directory.Delete(path, true);
        }

        [Test]
        public void AuthenticatedRoundTripIsImmutableAndHidesCardNames()
        {
            using var fixture = new SprintThreeFixture();
            fixture.FinishTurn();
            var snapshot = fixture.Server.CaptureCompletedTurn();
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            byte[] first = codec.Seal(in snapshot, 1234);
            byte[] second = codec.Seal(in snapshot, 1234);
            Assert.That(first, Is.Not.EqualTo(second));
            Assert.That(Encoding.UTF8.GetString(first), Does.Not.Contain("monster").And.Not.Contain("response"));
            Assert.That(codec.TryVerifyHeader(first, out var header), Is.True);
            Assert.That(header.MatchId, Is.EqualTo(snapshot.MatchId));
            Assert.That(header.TurnNumber, Is.EqualTo(1));
            var restored = codec.Unseal(first);
            Assert.That(restored.MatchId, Is.EqualTo(snapshot.MatchId));
            Assert.That(restored.Cards.Select(card => (card.Id, card.DefinitionId, card.Zone, card.Owner)),
                Is.EqualTo(snapshot.Cards.Select(card => (card.Id, card.DefinitionId, card.Zone, card.Owner))));
            Assert.That(restored.Decks[0].TopFirst, Is.EqualTo(snapshot.Decks[0].TopFirst));
            Assert.Throws<NotSupportedException>(() => ((IList<SavedSeat>)snapshot.Seats)[0] = snapshot.Seats[1]);
        }

        [TestCase(0)]
        [TestCase(6)]
        [TestCase(22)]
        [TestCase(34)]
        [TestCase(70)]
        [TestCase(-1)]
        public void AlteredMetadataCiphertextAndMacAreRejected(int offset)
        {
            using var fixture = new SprintThreeFixture();
            fixture.FinishTurn();
            var snapshot = fixture.Server.CaptureCompletedTurn();
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            byte[] envelope = codec.Seal(in snapshot, 1234);
            envelope[offset < 0 ? envelope.Length - 1 : offset] ^= 1;
            Assert.That(codec.TryVerifyHeader(envelope, out _), Is.False);
            Assert.Throws<InvalidDataException>(() => codec.Unseal(envelope));
        }

        [Test]
        public void AuthenticatedGzipBombIsRejectedBeforeJsonParsing()
        {
            using var fixture = new SprintThreeFixture();
            fixture.FinishTurn();
            var snapshot = fixture.Server.CaptureCompletedTurn();
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            byte[] valid = codec.Seal(in snapshot, 1234);
            byte[] bomb = AuthenticatedPayload(valid, new byte[EncryptedSaveSnapshotCodec.MaxDecompressedBytes + 1]);
            Assert.That(codec.TryVerifyHeader(bomb, out _), Is.True);
            Assert.Throws<InvalidDataException>(() => codec.Unseal(bomb));
            Assert.That(codec.TryVerifyHeader(new byte[65537], out _), Is.False);
        }

        [Test]
        public void RepositoryReplacesAtomicallyRotatesAndRejectsEscapingPaths()
        {
            using var fixture = new SprintThreeFixture();
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            var repository = new AtomicFileSaveRepository(_directory);
            for (int turn = 1; turn <= 4; turn++)
            {
                fixture.FinishTurn();
                var snapshot = fixture.Server.CaptureCompletedTurn();
                byte[] envelope = codec.Seal(in snapshot, 1000 + turn);
                repository.CommitAtomic(snapshot.MatchId.ToString("N"), turn, envelope);
                repository.CommitAtomic(snapshot.MatchId.ToString("N"), turn, envelope);
                fixture.Server.TryAdvanceTurn();
            }
            Assert.That(repository.ListMatchesAndTurns().Select(header => header.TurnNumber), Is.EqualTo(new[] { 4, 3, 2 }));
            Assert.Throws<ArgumentException>(() => repository.ReadEnvelope("../outside", 1));
            string directory = Path.Combine(_directory, "Match_" + fixture.Server.MatchId.ToString("N"));
            string orphan = Path.Combine(directory, "Turn_0005.sav.tmp");
            File.WriteAllBytes(orphan, new byte[3]);
            repository.CleanupOrphanedTempFiles();
            Assert.That(File.Exists(orphan), Is.False);
        }

        [Test]
        public void RecoveryFallsBackFromCorruptLatestTurnAndWaitsForEveryHuman()
        {
            using var fixture = new SprintThreeFixture();
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            var repository = new AtomicFileSaveRepository(_directory);
            for (int turn = 1; turn <= 3; turn++)
            {
                fixture.FinishTurn();
                var snapshot = fixture.Server.CaptureCompletedTurn();
                repository.CommitAtomic(snapshot.MatchId.ToString("N"), turn, codec.Seal(in snapshot, 1000 + turn));
                fixture.Server.TryAdvanceTurn();
            }
            string latest = Path.Combine(_directory, "Match_" + fixture.Server.MatchId.ToString("N"), "Turn_0003.sav");
            byte[] corrupt = File.ReadAllBytes(latest);
            corrupt[corrupt.Length - 1] ^= 1;
            File.WriteAllBytes(latest, corrupt);
            var recovery = new RecoveryLobbyService(codec, repository);
            Assert.That(recovery.SelectLatest(fixture.Server.MatchId), Is.True);
            Assert.That(recovery.Selected.CompletedTurn, Is.EqualTo(2));
            Assert.That(recovery.CanResume, Is.False);
            foreach (PlayerId seat in fixture.Seats)
                recovery.SetReady(seat, true);
            Assert.That(recovery.CanResume, Is.True);
            using var restored = recovery.Resume(fixture.Seats[1], fixture, new ServerClock(),
                new SprintThreeFixture.TestClock(), new DomainEventBus());
            Assert.That(restored.CurrentTurnNumber, Is.EqualTo(3));
            Assert.That(restored.CurrentTurnPhase, Is.EqualTo(TurnPhase.StartOfTurnPrep));
            Assert.That(restored.GetSeatSessionToken(fixture.Seats[1]),
                Is.Not.EqualTo(fixture.Server.GetSeatSessionToken(fixture.Seats[1])));
            Assert.That(recovery.CanResume, Is.False);
        }

        [Test]
        public async Task AutosaveCapturesBeforeAdvancingAndPublishesOnlyToRemoteHumans()
        {
            using var fixture = new SprintThreeFixture(4, true);
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            var repository = new AtomicFileSaveRepository(_directory);
            var recipients = new List<PlayerId>();
            fixture.Server.ConfigurePersistence(codec, repository, (seat, envelope) => recipients.Add(seat));
            fixture.FinishTurn();
            var snapshot = fixture.Server.CaptureCompletedTurn();
            Assert.That(fixture.Server.TryAdvanceTurn(), Is.True);
            await fixture.Server.DrainSavesAsync();
            Assert.That(recipients, Is.Empty);
            fixture.Server.PublishCompletedSaves();
            Assert.That(recipients, Is.EquivalentTo(fixture.Seats.Skip(1).Take(2)));
            byte[] bytes = repository.ReadEnvelope(snapshot.MatchId.ToString("N"), 1);
            var saved = codec.Unseal(bytes);
            Assert.That(saved.CompletedTurn, Is.EqualTo(1));
            Assert.That(saved.ActiveSeat, Is.EqualTo(snapshot.ActiveSeat));
            Assert.That(fixture.Server.TryReceiveReplicatedSave(bytes, false), Is.False);
            Assert.That(fixture.Server.TryReceiveReplicatedSave(bytes, true), Is.True);
            Assert.That(fixture.Server.TryReceiveReplicatedSave(bytes, true), Is.False);
            Assert.That(await fixture.Server.DrainSavesOnQuitAsync(), Is.True);
        }

        [Test]
        public void ExactStateAndNextDrawSurviveRecoveryByANonFirstSeat()
        {
            using var fixture = new SprintThreeFixture();
            for (int turn = 1; turn < 3; turn++)
            {
                fixture.FinishTurn();
                fixture.Server.TryAdvanceTurn();
            }
            fixture.FinishTurn();
            MatchSnapshot snapshot = fixture.Server.CaptureCompletedTurn();
            using var restored = MatchServer.RestoreSnapshot(snapshot, fixture.Seats[1], fixture,
                new ServerClock(), new SprintThreeFixture.TestClock(), new DomainEventBus());
            fixture.Server.TryAdvanceTurn();
            Assert.That(restored.CurrentTurnNumber, Is.EqualTo(4));
            Assert.That(restored.ActiveTurnPlayer, Is.EqualTo(fixture.Server.ActiveTurnPlayer));
            foreach (PlayerId seat in fixture.Seats)
                Assert.That(restored.GetClientUpdate(seat).View.Cards.Select(card => (card.Id, card.CardId, card.Zone, card.OwnerId)),
                    Is.EqualTo(fixture.Server.GetClientUpdate(seat).View.Cards.Select(card => (card.Id, card.CardId, card.Zone, card.OwnerId))));
            restored.TryKickOpenTheDoor(restored.ActiveTurnPlayer.Value);
            fixture.Server.TryKickOpenTheDoor(fixture.Server.ActiveTurnPlayer.Value);
            Assert.That(restored.GetPublicTable().Cards.Select(card => card.Id),
                Is.EqualTo(fixture.Server.GetPublicTable().Cards.Select(card => card.Id)));
        }

        [Test]
        public void SnapshotSubsystemStateSurvivesAndMissingOwnersAreRejected()
        {
            using var fixture = new SprintThreeFixture();
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            var participant = new Participant { Value = "contract-7;debtor=2;creditor=3;reserved=9" };
            fixture.Server.ConfigurePersistence(codec, new AtomicFileSaveRepository(_directory), participants: new[] { participant });
            fixture.FinishTurn();
            var snapshot = fixture.Server.CaptureCompletedTurn();
            participant.Value = "changed";
            Assert.That(snapshot.Sections[0].Payload, Does.StartWith("contract-7"));
            Assert.Throws<ArgumentException>(() => MatchServer.RestoreSnapshot(snapshot, fixture.Seats[0], fixture,
                new ServerClock(), new SprintThreeFixture.TestClock(), new DomainEventBus()));
            using var restored = MatchServer.RestoreSnapshot(snapshot, fixture.Seats[0], fixture,
                new ServerClock(), new SprintThreeFixture.TestClock(), new DomainEventBus(), new[] { participant });
            Assert.That(participant.Value, Is.EqualTo(snapshot.Sections[0].Payload));
        }

        [Test]
        public void GearLinksGenderPenaltyExileAndDeadSeatsSurviveRecovery()
        {
            var definitions = new Dictionary<string, CardDefinition>
            {
                ["monster"] = new CardDefinition("monster", "base_game", CardDeckType.Door, CardCategory.Monster, 12),
                ["hireling"] = new CardDefinition("hireling", "base_game", CardDeckType.Treasure, CardCategory.Special,
                    specialHandlerId: "hireling", bonus: new CardBonus(1)),
                ["armour"] = new CardDefinition("armour", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    bonus: new CardBonus(3), slot: CardSlot.Armor, isBig: true),
                ["helmet"] = new CardDefinition("helmet", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    bonus: new CardBonus(2), slot: CardSlot.Head),
                ["cheat"] = new CardDefinition("cheat", "base_game", CardDeckType.Treasure, CardCategory.Special,
                    specialHandlerId: "cheat_attach_to_item"),
                ["enhancer"] = new CardDefinition("enhancer", "base_game", CardDeckType.Treasure, CardCategory.ItemEnhancer,
                    enhancerData: new CardEnhancerData(itemBonusDelta: 2)),
                ["exile"] = new CardDefinition("exile", "base_game", CardDeckType.Treasure, CardCategory.Special)
            };
            var loaded = new LoadedCardCatalog(new[] { "base_game", "unnatural_axe" }, definitions, new byte[32], 18);
            var events = new DomainEventBus();
            var deck = new CardDeckEngine(17, loaded, events);
            var owner = new PlayerId(1);
            deck.Draw(CardDeckType.Treasure, owner, 6);
            CardInstanceId Id(string key) => deck.Cards.Single(card => card.Definition.CardId == key).Id;
            using var hirelings = new HirelingController(deck, events);
            using var cheats = new CheatAttachmentService(deck, events, hirelings);
            using var enhancers = new ItemEnhancerTracker(deck, events);
            Assert.That(hirelings.TryPlay(owner, Id("hireling"), true, false), Is.True);
            Assert.That(hirelings.TryCarry(owner, Id("armour"), true, false), Is.True);
            Assert.That(cheats.TryAttach(owner, Id("cheat"), Id("helmet"), true, false), Is.True);
            var character = new CharacterState(owner, "male", deck);
            Assert.That(enhancers.TryAttach(owner, Id("enhancer"), Id("helmet"), character.BonusIdentity), Is.True);
            Assert.That(deck.TryMove(Id("exile"), CardZone.Resolving, owner), Is.True);
            Assert.That(deck.TryMove(Id("exile"), CardZone.ExiledFromMatch, null), Is.True);
            var seats = new[]
            {
                new SavedSeat(1, "One", false, "male", 6, -5, 0),
                new SavedSeat(2, "Two", false, "female", 3, 0, 2),
                new SavedSeat(3, "Three", false, "male", 1, 0, 0)
            };
            var snapshot = new MatchSnapshot(Guid.NewGuid(), 17, 3, 2, new string('0', 64),
                loaded.EnabledExpansionIds, true, seats, deck.CaptureCards(), deck.CaptureDecks(),
                hirelings.CaptureLinks().Concat(cheats.CaptureLinks()).Concat(enhancers.CaptureLinks()),
                123UL, 456UL, Array.Empty<SavedSection>());
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            var decoded = codec.Unseal(codec.Seal(in snapshot, 1234));
            using var restored = MatchServer.RestoreSnapshot(decoded, new PlayerId(2), new FixedCatalog(loaded),
                new ServerClock(), new SprintThreeFixture.TestClock(), new DomainEventBus());
            Assert.That(restored.CurrentTurnNumber, Is.EqualTo(4));
            Assert.That(restored.ActiveTurnPlayer, Is.EqualTo(owner));
            Assert.That(restored.GetTotalGearBonus(owner), Is.EqualTo(8));
            Assert.That(restored.GetPlayerLevel(owner), Is.EqualTo(6));
            Assert.That(restored.IsAwaitingRespawn(new PlayerId(2)), Is.True);
            Assert.That(restored.Lobby.AllowHelperBailoutEscape, Is.True);
            Assert.That(restored.Lobby.EnabledExpansions, Is.EqualTo(loaded.EnabledExpansionIds));
            Assert.That(restored.GetPublicTable().Cards.Single(card => card.Id == Id("exile")).Zone,
                Is.EqualTo(CardZone.ExiledFromMatch));
            Assert.That(restored.TryKickOpenTheDoor(owner), Is.True);
            restored.ResolveCombatVictory(1);
            restored.TryEndTurn(owner);
            MatchSnapshot next = restored.CaptureCompletedTurn();
            Assert.That(next.Seats[0].PendingCombatPenalty, Is.Zero);
            Assert.That(next.ReactionRngState, Is.EqualTo(123UL));
            Assert.That(next.DeathRngState, Is.EqualTo(456UL));
        }

        [Test]
        public async Task FailedBackgroundWriteCanBeRetriedWithoutStoppingLaterSaves()
        {
            using var fixture = new SprintThreeFixture();
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            var repository = new FailOnceRepository(new AtomicFileSaveRepository(_directory));
            fixture.Server.ConfigurePersistence(codec, repository);
            fixture.FinishTurn();
            var snapshot = fixture.Server.CaptureCompletedTurn();
            Assert.That(fixture.Server.TryAdvanceTurn(), Is.True);
            bool writeFailed = false;
            try
            {
                await fixture.Server.DrainSavesAsync();
            }
            catch (IOException)
            {
                writeFailed = true;
            }
            Assert.That(writeFailed, Is.True);
            await fixture.Server.SaveSnapshotAsync(snapshot);
            Assert.That(repository.ListMatchesAndTurns().Count, Is.EqualTo(1));
            fixture.FinishTurn();
            fixture.Server.TryAdvanceTurn();
            await fixture.Server.DrainSavesAsync();
            Assert.That(repository.ListMatchesAndTurns().Select(header => header.TurnNumber), Is.EqualTo(new[] { 2, 1 }));
        }

        [Test]
        public async Task ConcurrentRepositoryInstancesKeepThreeCompleteEnvelopes()
        {
            using var fixture = new SprintThreeFixture();
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            var first = new AtomicFileSaveRepository(_directory);
            var second = new AtomicFileSaveRepository(_directory);
            var saves = new List<(int Turn, byte[] Envelope)>();
            for (int i = 1; i <= 4; i++)
            {
                fixture.FinishTurn();
                var snapshot = fixture.Server.CaptureCompletedTurn();
                saves.Add((i, codec.Seal(in snapshot, 1234 + i)));
                fixture.Server.TryAdvanceTurn();
            }
            string match = fixture.Server.MatchId.ToString("N");
            await Task.WhenAll(saves.Select(save => Task.Run(() =>
            {
                first.CommitAtomic(match, save.Turn, save.Envelope);
                second.CommitAtomic(match, save.Turn, save.Envelope);
            })));
            Assert.That(first.ListMatchesAndTurns().Select(header => header.TurnNumber), Is.EqualTo(new[] { 4, 3, 2 }));
            foreach (var header in first.ListMatchesAndTurns())
                Assert.That(codec.TryVerifyHeader(first.ReadEnvelope(match, header.TurnNumber), out _), Is.True);
        }

        [Test]
        public async Task SnapshotCopyHeaderListingAndQuitDrainMeetTheirBudgets()
        {
            using var fixture = new SprintThreeFixture();
            using var codec = new EncryptedSaveSnapshotCodec(_material);
            var repository = new AtomicFileSaveRepository(_directory);
            fixture.Server.ConfigurePersistence(codec, repository);
            fixture.FinishTurn();
            fixture.Server.CaptureCompletedTurn();
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 50; i++)
                fixture.Server.CaptureCompletedTurn();
            double copyMs = stopwatch.Elapsed.TotalMilliseconds / 50;
            Assert.That(copyMs, Is.LessThanOrEqualTo(1));
            fixture.Server.TryAdvanceTurn();
            stopwatch.Restart();
            Assert.That(await fixture.Server.DrainSavesOnQuitAsync(), Is.True);
            double drainMs = stopwatch.Elapsed.TotalMilliseconds;
            Assert.That(drainMs, Is.LessThan(2000));
            repository.ListMatchesAndTurns();
            stopwatch.Restart();
            for (int i = 0; i < 20; i++)
                repository.ListMatchesAndTurns();
            double scanMs = stopwatch.Elapsed.TotalMilliseconds / 20;
            Assert.That(scanMs, Is.LessThan(5));
            TestContext.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "96-card fixture copy average {0:F6} ms, one-header scan average {1:F6} ms, quit drain {2:F6} ms",
                copyMs, scanMs, drainMs));
        }

        private sealed class FixedCatalog : ICardCatalogLoader
        {
            private readonly LoadedCardCatalog _catalog;
            public FixedCatalog(LoadedCardCatalog catalog) => _catalog = catalog;
            public LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> expansions, bool verifyManifestHashes) => _catalog;
        }

        private sealed class FailOnceRepository : ISaveRepository
        {
            private readonly ISaveRepository _inner;
            private bool _failed;
            public FailOnceRepository(ISaveRepository inner) => _inner = inner;
            public void CommitAtomic(string matchHexId, int turnNumber, ReadOnlySpan<byte> envelope)
            {
                if (!_failed)
                {
                    _failed = true;
                    throw new IOException("Injected write failure.");
                }
                _inner.CommitAtomic(matchHexId, turnNumber, envelope);
            }
            public IReadOnlyList<SaveHeaderMetadata> ListMatchesAndTurns() => _inner.ListMatchesAndTurns();
            public byte[] ReadEnvelope(string matchHexId, int turnNumber) => _inner.ReadEnvelope(matchHexId, turnNumber);
            public void CleanupOrphanedTempFiles() => _inner.CleanupOrphanedTempFiles();
        }

        private sealed class Participant : IMatchSnapshotParticipant
        {
            public string Value;
            public string Key => "trade";
            public string Capture() => Value;
            public void ValidateRestore(string payload)
            {
                if (payload == null)
                    throw new ArgumentException();
            }
            public void Restore(string payload) => Value = payload;
        }

        private byte[] AuthenticatedPayload(byte[] basis, byte[] payload)
        {
            using var compressed = new MemoryStream();
            using (var gzip = new GZipStream(compressed, CompressionLevel.Optimal, true))
                gzip.Write(payload, 0, payload.Length);
            Guid match = new Guid(basis.AsSpan(6, 16));
            byte[] salt = basis.AsSpan(34, 16).ToArray();
            byte[] enc = HkdfSha256.Derive(_material, salt, "MPCS-v1-enc", match);
            byte[] mac = HkdfSha256.Derive(_material, salt, "MPCS-v1-mac", match);
            using var aes = Aes.Create();
            aes.Key = enc;
            aes.IV = basis.AsSpan(50, 16).ToArray();
            using var encryptor = aes.CreateEncryptor();
            byte[] input = compressed.ToArray();
            byte[] cipher = encryptor.TransformFinalBlock(input, 0, input.Length);
            byte[] envelope = new byte[70 + cipher.Length + 32];
            Array.Copy(basis, envelope, 70);
            BinaryPrimitives.WriteInt32LittleEndian(envelope.AsSpan(66), cipher.Length);
            cipher.CopyTo(envelope, 70);
            using var hmac = new HMACSHA256(mac);
            hmac.ComputeHash(envelope, 0, envelope.Length - 32).CopyTo(envelope, envelope.Length - 32);
            return envelope;
        }
    }
}
