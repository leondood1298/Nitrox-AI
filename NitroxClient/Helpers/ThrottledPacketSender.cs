using System;
using System.Collections.Generic;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using Nitrox.Model.Packets;

namespace NitroxClient.Helpers
{
    /// <summary>
    ///     Sends at most one packet per key and throttle time; a key is forgotten once its time is up with nothing waiting.
    /// </summary>
    public class ThrottledPacketSender
    {
        private readonly Dictionary<object, ThrottledPacket> throttledPackets = new();
        private readonly List<object> expiredKeys = new();
        private readonly IPacketSender packetSender;

        public ThrottledPacketSender(IPacketSender packetSender)
        {
            this.packetSender = packetSender;
        }

        internal Func<DateTime> Clock { get; set; } = () => DateTime.UtcNow;

        internal int Count => throttledPackets.Count;

        public void Update()
        {
            DateTime now = Clock();
            foreach (KeyValuePair<object, ThrottledPacket> pair in throttledPackets)
            {
                ThrottledPacket throttledPacket = pair.Value;
                if (throttledPacket.SendTime > now)
                {
                    continue;
                }
                if (throttledPacket.WasSend)
                {
                    expiredKeys.Add(pair.Key);
                    continue;
                }

                if (packetSender.Send(throttledPacket.Packet))
                {
                    throttledPacket.MarkSent(now);
                }
            }

            foreach (object key in expiredKeys)
            {
                throttledPackets.Remove(key);
            }
            expiredKeys.Clear();
        }

        /// <param name="merge">Combines the pending packet with the new one; without it the new one replaces it.</param>
        public bool SendThrottled<T>(T packet, Func<T, object> dedupeMethod, float throttleTime = 0.2f, Func<T, T, T> merge = null) where T : Packet
        {
            if (PacketSuppressor<T>.IsSuppressed)
            {
                return false;
            }

            object dedupeKey = dedupeMethod.Invoke(packet);
            DateTime now = Clock();

            if (throttledPackets.TryGetValue(dedupeKey, out ThrottledPacket throttledPacket))
            {
                if (merge != null && !throttledPacket.WasSend && throttledPacket.Packet is T pending)
                {
                    packet = merge(pending, packet);
                }
                throttledPacket.ReplacePacket(packet, throttleTime);
                return true;
            }

            throttledPacket = new(packet, throttleTime, now);
            throttledPackets.Add(dedupeKey, throttledPacket);
            packetSender.Send(packet);
            // It's very important to set WasSend to true, otherwise the packet will be sent again in Update()
            throttledPacket.WasSend = true;
            return true;
        }

        public bool RemovePendingPackets(object dedupeKey)
        {
            return throttledPackets.Remove(dedupeKey);
        }

        /// <summary>
        ///     Called before unloaded cells are reported, as the server then drops what we send for their entities.
        /// </summary>
        public void FlushPending()
        {
            DateTime now = Clock();
            foreach (ThrottledPacket throttledPacket in throttledPackets.Values)
            {
                if (!throttledPacket.WasSend && packetSender.Send(throttledPacket.Packet))
                {
                    throttledPacket.MarkSent(now);
                }
            }
        }

        public bool TryTakePendingPacket<T>(object dedupeKey, out T pending) where T : Packet
        {
            pending = null;
            if (!throttledPackets.TryGetValue(dedupeKey, out ThrottledPacket throttledPacket))
            {
                return false;
            }
            throttledPackets.Remove(dedupeKey);
            if (throttledPacket.WasSend || throttledPacket.Packet is not T packet)
            {
                return false;
            }
            pending = packet;
            return true;
        }

        private class ThrottledPacket
        {
            public DateTime SendTime { get; private set; }

            public Packet Packet { get; private set; }
            public bool WasSend { get; set; }
            private float throttleTime;
            private DateTime lastSendTime;

            public ThrottledPacket(Packet packet, float throttleTime, DateTime now)
            {
                this.throttleTime = throttleTime;
                lastSendTime = now;
                SendTime = now.AddSeconds(throttleTime);
                Packet = packet;
            }

            public void MarkSent(DateTime now)
            {
                WasSend = true;
                lastSendTime = now;
                SendTime = now.AddSeconds(throttleTime);
            }

            public void ReplacePacket(Packet packet, float throttleTime)
            {
                Packet = packet;
                this.throttleTime = throttleTime;
                // A packet already waiting keeps its earlier time: a hit report must not wait for a healing report's longer time
                DateTime ownSendTime = lastSendTime.AddSeconds(throttleTime);
                if (WasSend || ownSendTime < SendTime)
                {
                    SendTime = ownSendTime;
                }
                WasSend = false;
            }
        }
    }
}
