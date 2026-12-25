using UnityEngine;

namespace HommClone.AI
{
    /// <summary>
    /// Lets the Battle Lab play out for real what a search only simulates, without changing the game's scripts.
    /// </summary>
    public sealed partial class VirtualBattleState
    {
        public ulong LabGetHolders(VirtualStackState stack) => GetHolders(stack);
        public void LabSufferTurnStart(VirtualStackState stack) => SufferTurnStart(stack);
        public void LabRaidEnemyMana(VirtualStackState stack) => RaidEnemyMana(stack);
        public void LabSendSwarm(VirtualStackState hive) => SendSwarm(hive);
        public void LabPassTime(float ticks) => PassTime(ticks);
        public void LabAttackInFrenzy(VirtualStackState stack) => AttackInFrenzy(stack);
        public void LabSufferDecay(VirtualStackState stack) => SufferDecay(stack);
        public int LabGetCloudDamage(VirtualStackState stack, Vector2Int tile) => GetCloudDamage(stack, tile);
        public void LabResolveDive(VirtualStackState diver) => ResolveDive(diver);

        /// <summary>
        /// Forgets the reserved places for summoned stacks. The ones in use become ordinary stacks.
        /// </summary>
        public void LabReleaseSlots()
        {
            stacks.RemoveAll(stack => stack.IsEmptySlot);
            _firstSlot = int.MaxValue;
        }
    }
}
