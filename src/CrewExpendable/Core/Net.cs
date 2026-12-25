using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>Messages between the host and the other players. Bodies are normal networked items; this adds how each one
    /// looks and lies, and what it and found gear are worth or have left. A player's game asks for a body's look until it
    /// gets an answer, so someone who joins late sees them too.</summary>
    internal static class Net
    {
        class Msg { public ulong Id; public BodyLook Look; public int Value; public string Text; public List<string> Letters; public float Seconds; public bool Outside, Keep; public List<LetterLog.Entry> Log; public LetterLog.Entry Entry; public float[] At; /* where the item is now, inside its parent; null while held */ }
        const string MAsk = "CrewExpendable.Ask", MLook = "CrewExpendable.Look", MValue = "CrewExpendable.Value",
            MAskNote = "CrewExpendable.AskNote", MNote = "CrewExpendable.Note", MLetters = "CrewExpendable.Letters", MRaised = "CrewExpendable.Raised",
            MAskLog = "CrewExpendable.AskLog", MLog = "CrewExpendable.Log", MEntry = "CrewExpendable.Entry";

        const int HeadroomBytes = 16;           // room for an id, or for a text's length next to the text
        const int MaxMessageBytes = 1 << 20;    // the most one message may grow to (a letter log can be long)
        const float ValueWaitSeconds = 10f;     // how long a player's game waits for found gear to arrive before giving up on its value

        static NetworkManager NM => NetworkManager.Singleton;
        public static bool IsHost => NM != null && NM.IsServer;

        public static void Init()
        {
            var cm = NM?.CustomMessagingManager;
            if (cm == null) return;
            foreach (var n in new[] { MAsk, MLook, MValue }) cm.UnregisterNamedMessageHandler(n);
            foreach (var n in new[] { MAskNote, MNote, MLetters, MRaised, MAskLog, MLog, MEntry }) cm.UnregisterNamedMessageHandler(n);
            cm.RegisterNamedMessageHandler(MAskNote, (who, r) =>
            {
                if (!IsHost) return;
                r.ReadValueSafe(out ulong id);
                var n = Find<CrewNote>(id);
                if (n != null) Send(MNote, new Msg { Id = id, Text = n.ReadAndKeep() }, who);
            });
            cm.RegisterNamedMessageHandler(MNote, (who, r) =>
            {
                if (IsHost || who != NetworkManager.ServerClientId) return;
                var m = Read(r);
                if (m?.Text != null) Find<CrewNote>(m.Id)?.Open(m.Text);
            });
            cm.RegisterNamedMessageHandler(MAskLog, (who, r) => { if (IsHost) Send(MLog, new Msg { Log = LetterLog.All }, who); });
            cm.RegisterNamedMessageHandler(MLog, (who, r) =>
            {
                if (IsHost || who != NetworkManager.ServerClientId) return;
                var m = Read(r);
                if (m != null) LetterLog.Sync(m.Log);
            });
            cm.RegisterNamedMessageHandler(MEntry, (who, r) =>
            {
                if (IsHost || who != NetworkManager.ServerClientId) return;
                var m = Read(r);
                if (m?.Entry != null) LetterLog.Got(m.Entry);
            });
            cm.RegisterNamedMessageHandler(MRaised, (who, r) =>
            {
                if (IsHost || who != NetworkManager.ServerClientId) return;
                var m = Read(r);
                if (m?.Look != null) StartOfRound.Instance.StartCoroutine(Raise.Apply(m.Id, m.Look, m.Outside, m.Keep));
            });
            cm.RegisterNamedMessageHandler(MLetters, (who, r) =>
            {
                if (IsHost || who != NetworkManager.ServerClientId) return;
                var m = Read(r);
                if (m?.Letters != null) StartOfRound.Instance.StartCoroutine(FamilyLetters.ShowLetters(m.Letters, m.Seconds));
            });
            cm.RegisterNamedMessageHandler(MAsk, (who, r) =>
            {
                if (!IsHost) return;
                r.ReadValueSafe(out ulong id);
                var b = Find(id);
                if (b?.Look?.Pose != null) Send(MLook, Message(b), who); // otherwise it's still settling, and they'll ask again
            });
            cm.RegisterNamedMessageHandler(MLook, (who, r) =>
            {
                if (IsHost || who != NetworkManager.ServerClientId) return;
                var m = Read(r); var b = m == null ? null : Find(m.Id);
                if (b == null || m.Look == null) return; // not here yet: it asks once it is
                b.Show(m.Look, m.At);
                b.SetScrapValue(m.Value);
            });
            cm.RegisterNamedMessageHandler(MValue, (who, r) =>
            {
                if (IsHost || who != NetworkManager.ServerClientId) return;
                var m = Read(r);
                if (m != null) StartOfRound.Instance.StartCoroutine(SetValue(m.Id, m.Value));
            });
        }

        static Msg Message(CrewBody b) => new Msg
        {
            Id = b.NetworkObjectId,
            Look = b.Look,
            Value = b.scrapValue,
            At = b.isHeld ? null : new[] { b.targetFloorPosition.x, b.targetFloorPosition.y, b.targetFloorPosition.z },
        };

        static Msg Read(FastBufferReader r)
        {
            try { r.ReadValueSafe(out string s); return JsonConvert.DeserializeObject<Msg>(s); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't read a message from the host: {e.Message}"); return null; }
        }

        static CrewBody Find(ulong id) => Find<CrewBody>(id);
        internal static T Find<T>(ulong id) where T : Component =>
            NM?.SpawnManager != null && NM.SpawnManager.SpawnedObjects.TryGetValue(id, out var no) && no != null ? no.GetComponent<T>() : null;

        public static void Ask(ulong id) => AskFor(MAsk, id);
        public static void AskNote(ulong id) => AskFor(MAskNote, id);
        public static void AskLog() => AskFor(MAskLog, 0);

        /// <summary>Host: a found letter was read, so it's on everyone's terminal.</summary>
        public static void SendLetter(LetterLog.Entry e) => ToOthers(MEntry, new Msg { Entry = e });

        /// <summary>Host: everyone sees these after the receipt.</summary>
        public static void SendLetters(List<string> letters, float seconds)
        {
            ToOthers(MLetters, new Msg { Letters = letters, Seconds = seconds });
            StartOfRound.Instance.StartCoroutine(FamilyLetters.ShowLetters(letters, seconds));
        }

        /// <summary>Host: this new mimic is a raised body, with this look.</summary>
        public static void SendRaised(ulong id, BodyLook look, bool outside, bool keep)
        {
            ToOthers(MRaised, new Msg { Id = id, Look = look, Outside = outside, Keep = keep });
            StartOfRound.Instance.StartCoroutine(Raise.Apply(id, look, outside, keep));
        }

        static void AskFor(string name, ulong id)
        {
            if (NM?.CustomMessagingManager == null) return;
            using (var w = new FastBufferWriter(HeadroomBytes, Allocator.Temp))
            {
                w.WriteValueSafe(id);
                NM.CustomMessagingManager.SendNamedMessage(name, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
            }
        }

        /// <summary>Host: this body has settled.</summary>
        public static void SendLook(CrewBody b) => ToOthers(MLook, Message(b));

        /// <summary>Host: what a piece of found gear that's scrap is worth (and it isn't counted). Not the game's SyncScrapValuesClientRpc: that resets the moon's totals.</summary>
        public static void SendValue(GrabbableObject g, int value) => ToOthers(MValue, new Msg { Id = g.NetworkObjectId, Value = value });

        static IEnumerator SetValue(ulong id, int value)
        {
            for (float end = Time.time + ValueWaitSeconds; Time.time < end;)
            {
                if (NM?.SpawnManager != null && NM.SpawnManager.SpawnedObjects.TryGetValue(id, out var no) && no != null)
                {
                    var g = no.GetComponent<GrabbableObject>();
                    if (g != null) { g.SetScrapValue(value); Uncounted.Mark(g); }
                    yield break;
                }
                yield return null;
            }
        }

        static void ToOthers(string name, Msg m)
        {
            if (!IsHost) return;
            foreach (var c in NM.ConnectedClientsIds) if (c != NM.LocalClientId) Send(name, m, c);
        }

        static void Send(string name, Msg m, ulong to)
        {
            var s = JsonConvert.SerializeObject(m);
            using (var w = new FastBufferWriter(FastBufferWriter.GetWriteSize(s) + HeadroomBytes, Allocator.Temp, MaxMessageBytes))
            {
                w.WriteValueSafe(s);
                NM.CustomMessagingManager.SendNamedMessage(name, to, w, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }
    }
}
