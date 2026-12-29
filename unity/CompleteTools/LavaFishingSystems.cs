using System;
using System.Collections.Generic;
using PlayerState;
using Unity.Entities;
using UnityEngine;

namespace CompleteTools
{
    /// <summary>
    /// Lets the Relucite Fishing Rod fish in lava. The game allows lava only for two hardcoded rods, Galaxite and
    /// Solarite (<c>PlayerState.Fishing.UpdateState</c>, <c>Pug.Other:381684</c> on 1.3.1.3), inside the
    /// Burst-compiled job of <c>UpdatePlayerStateSystem</c>. Instead of taking that whole system off Burst for a patch,
    /// this system shows it the Solarite rod's id for the length of its update; <see cref="LavaFishingRestoreSystem"/>
    /// puts the real id back.
    /// <para>
    /// Only <see cref="EquippedObjectCD"/> is touched, not the inventory. The fishing state reads the id there for the
    /// lava check and for "is this still a fishing rod", which the Solarite rod answers alike; fishing power comes
    /// from the player's conditions.
    /// </para>
    /// <para>
    /// Runs last in its group, because the systems before it should see the real rod. Client and server both need it:
    /// the client predicts the player state.
    /// </para>
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation | WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(BeforeUpdateStateSystemGroup), OrderLast = true)]
    public partial class LavaFishingSwapSystem : SystemBase
    {
        internal const ObjectID StandIn = ObjectID.SolariteFishingRod;

        /// <summary>Players whose rod is swapped right now; emptied by <see cref="LavaFishingRestoreSystem"/>.</summary>
        internal readonly List<Entity> Swapped = new List<Entity>();

        private ObjectID _rod;
        private bool _logged;

        internal ObjectID Rod => _rod;

        protected override void OnCreate()
        {
            _rod = (ObjectID)FixedObjectIds.ByName["ReluciteFishingRod"];
        }

        protected override void OnUpdate()
        {
            try
            {
                // Nearly every tick ends here. The query below asks for write access and for the player state, so it
                // waits for every job using either; this one waits only for jobs that write EquippedObjectCD.
                bool held = false;
                foreach (var equipped in SystemAPI.Query<RefRO<EquippedObjectCD>>().WithAll<Simulate>())
                {
                    if (equipped.ValueRO.containedObject.objectID == _rod)
                    {
                        held = true;
                        break;
                    }
                }
                if (!held)
                    return;

                foreach (
                    var (state, equipped, entity) in SystemAPI.Query<RefRO<PlayerStateCD>, RefRW<EquippedObjectCD>>().WithAll<Simulate>().WithEntityAccess()
                )
                {
                    if (equipped.ValueRO.containedObject.objectID != _rod || !state.ValueRO.HasAnyState(PlayerStateEnum.Fishing))
                        continue;

                    // Listed before the write, so that a swapped rod is always one the restore knows about.
                    Swapped.Add(entity);
                    equipped.ValueRW.containedObject.objectData.objectID = StandIn;
                }

                if (Swapped.Count > 0 && !_logged)
                {
                    _logged = true;
                    Debug.Log($"[CompleteTools] Lava fishing active for the Relucite Fishing Rod in {World.Name}.");
                }
            }
            catch (Exception e)
            {
                FaultLog.Error("LavaFishingSwap", e);
            }
        }
    }

    /// <summary>
    /// Undoes <see cref="LavaFishingSwapSystem"/> right after the player state update, first in its group, so that no
    /// later system, ghost snapshot or save sees the stand-in id.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation | WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(AfterUpdateStateSystemGroup), OrderFirst = true)]
    public partial class LavaFishingRestoreSystem : SystemBase
    {
        private LavaFishingSwapSystem _swap;

        protected override void OnCreate()
        {
            _swap = World.GetOrCreateSystemManaged<LavaFishingSwapSystem>();
        }

        protected override void OnUpdate()
        {
            // The usual case. Nothing below may run then: the component access waits for the player state job.
            if (_swap.Swapped.Count == 0)
                return;

            foreach (var entity in _swap.Swapped)
            {
                // One try per player: a fault with one must not leave the others on the stand-in id.
                try
                {
                    if (!EntityManager.HasComponent<EquippedObjectCD>(entity))
                        continue;
                    var equipped = EntityManager.GetComponentData<EquippedObjectCD>(entity);
                    if (equipped.containedObject.objectID != LavaFishingSwapSystem.StandIn)
                        continue;
                    equipped.containedObject.objectData.objectID = _swap.Rod;
                    EntityManager.SetComponentData(entity, equipped);
                }
                catch (Exception e)
                {
                    FaultLog.Error("LavaFishingRestore", e);
                }
            }
            _swap.Swapped.Clear();
        }
    }
}
