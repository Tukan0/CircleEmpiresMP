using System.Collections.Generic;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public struct InterpState
    {
        public int StartX;
        public int StartY;
        public int TargetX;
        public int TargetY;
        public float Elapsed;
        public float Duration;
        public float MovingGrace;
    }

    public class NetEntityRegistry
    {
        public readonly Dictionary<uint, Thing> NetIdToThing = new Dictionary<uint, Thing>();
        public readonly Dictionary<Thing, uint> ThingToNetId = new Dictionary<Thing, uint>();
        public readonly Dictionary<uint, InterpState> Interps = new Dictionary<uint, InterpState>();

        public int Count => NetIdToThing.Count;

        public void Register(uint netId, Thing thing)
        {
            if (netId == 0 || thing == null) return;
            Thing oldThing;
            if (NetIdToThing.TryGetValue(netId, out oldThing) && oldThing != null && oldThing != thing)
            {
                ThingToNetId.Remove(oldThing);
            }
            uint oldId;
            if (ThingToNetId.TryGetValue(thing, out oldId) && oldId != netId)
            {
                NetIdToThing.Remove(oldId);
                Interps.Remove(oldId);
            }
            NetIdToThing[netId] = thing;
            ThingToNetId[thing] = netId;
        }

        public void Unregister(uint netId)
        {
            Thing thing;
            if (NetIdToThing.TryGetValue(netId, out thing))
            {
                NetIdToThing.Remove(netId);
                if (thing != null) ThingToNetId.Remove(thing);
            }
            Interps.Remove(netId);
        }

        public void Unregister(Thing thing)
        {
            if (thing == null) return;
            uint netId;
            if (ThingToNetId.TryGetValue(thing, out netId))
            {
                ThingToNetId.Remove(thing);
                NetIdToThing.Remove(netId);
                Interps.Remove(netId);
            }
        }

        public Thing GetThing(uint netId)
        {
            Thing thing;
            if (NetIdToThing.TryGetValue(netId, out thing))
            {
                if (thing != null && thing.hasBeenDestroyed == 0)
                {
                    return thing;
                }
                NetIdToThing.Remove(netId);
                Interps.Remove(netId);
            }
            return null;
        }

        public uint GetNetId(Thing thing)
        {
            if (thing == null) return 0;
            uint id;
            if (ThingToNetId.TryGetValue(thing, out id))
            {
                return id;
            }
            return (uint)Mathf.Max(0, thing.permaId);
        }

        public void Clear()
        {
            NetIdToThing.Clear();
            ThingToNetId.Clear();
            Interps.Clear();
        }
    }
}
