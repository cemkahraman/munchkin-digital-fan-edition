using System;
using System.IO;
using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>Connects special items to death/effect events and the encrypted snapshot boundary.</summary>
    public sealed class CharacterDeathLootingAdapter : IMatchSnapshotParticipant, IDisposable
    {
        public const string SnapshotKey = "character_special_items";
        private readonly CursedThingyService _curses;
        private readonly BoomerangReturnTracker _boomerangs;
        private readonly CardDeckEngine _deck;
        private readonly Func<PlayerId, bool> _isSeat;
        private readonly EventSubscription _deaths;
        private readonly EventSubscription _effects;

        public CharacterDeathLootingAdapter(CursedThingyService curses, BoomerangReturnTracker boomerangs,
            CardDeckEngine deck, IDomainEventBus events, Func<PlayerId, bool> isSeat)
        {
            _curses = curses ?? throw new ArgumentNullException(nameof(curses));
            _boomerangs = boomerangs ?? throw new ArgumentNullException(nameof(boomerangs));
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _isSeat = isSeat ?? throw new ArgumentNullException(nameof(isSeat));
            _deaths = events.Subscribe<PlayerDiedEvent>(OnDeath);
            _effects = events.Subscribe<CardEffectRequestedEvent>(OnEffect);
        }

        public string Key => SnapshotKey;

        public string Capture()
        {
            using var buffer = new MemoryStream();
            using (var writer = new BinaryWriter(buffer, System.Text.Encoding.UTF8, true))
            {
                writer.Write(1);
                var cursed = _curses.Capture();
                writer.Write(cursed.Count);
                foreach (CardInstanceId item in cursed)
                    writer.Write(item.Value);
                var returns = _boomerangs.Capture();
                writer.Write(returns.Count);
                foreach (SavedLink pending in returns)
                {
                    writer.Write(pending.Source);
                    writer.Write(pending.Owner);
                    writer.Write(pending.Target.Value);
                }
            }
            return Convert.ToBase64String(buffer.ToArray());
        }

        public void ValidateRestore(string payload) => Decode(payload);

        public void Restore(string payload)
        {
            var state = Decode(payload);
            _curses.Restore(state.Cursed);
            _boomerangs.Restore(state.Returns);
        }

        private (CardInstanceId[] Cursed, SavedLink[] Returns) Decode(string payload)
        {
            if (payload == null || payload.Length > 32768)
                throw new ArgumentException("Invalid special item snapshot.");
            byte[] bytes = Convert.FromBase64String(payload);
            using var buffer = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(buffer);
            if (bytes.Length < 12 || reader.ReadInt32() != 1)
                throw new ArgumentException("Unknown special item snapshot version.");
            int count = reader.ReadInt32();
            if (count < 0 || count > _deck.Cards.Count || count > (buffer.Length - buffer.Position - 4) / 4)
                throw new ArgumentException("Invalid persistent curse count.");
            var cursed = new CardInstanceId[count];
            for (int i = 0; i < count; i++)
                cursed[i] = new CardInstanceId(reader.ReadInt32());
            int pendingCount = reader.ReadInt32();
            if (pendingCount < 0 || pendingCount > _deck.Cards.Count || pendingCount != (buffer.Length - buffer.Position) / 12 ||
                (buffer.Length - buffer.Position) % 12 != 0)
                throw new ArgumentException("Invalid pending return count.");
            var returns = new SavedLink[pendingCount];
            for (int i = 0; i < pendingCount; i++)
            {
                int id = reader.ReadInt32();
                int owner = reader.ReadInt32();
                int turn = reader.ReadInt32();
                if (!_isSeat(new PlayerId(owner)))
                    throw new ArgumentException("Unknown return owner.");
                returns[i] = new SavedLink("boomerang_return", id, turn, owner);
            }
            _curses.ValidateRestore(cursed);
            _boomerangs.ValidateRestore(returns);
            return (cursed, returns);
        }

        private void OnDeath(in PlayerDiedEvent death)
        {
            _curses.CleanseForDeath(death.PlayerId);
            _boomerangs.CancelForDeath(death.PlayerId);
        }

        private void OnEffect(in CardEffectRequestedEvent effect)
        {
            if (effect.Definition.SpecialHandlerId == "curse_cursed_thingy" && effect.TargetId.HasValue)
                _curses.TryApply(effect.TargetId.Value);
        }

        public void Dispose()
        {
            _deaths.Dispose();
            _effects.Dispose();
        }
    }
}
