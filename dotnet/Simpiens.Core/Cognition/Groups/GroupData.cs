namespace Simpiens.Cognition.Groups
{
    /// <summary>
    /// Unmanaged snapshot struct embedded in SharedWorldSnapshot for lock-free worker queries.
    /// Represents the physical and organizational state of a group.
    /// </summary>
    public readonly struct GroupData
    {
        public readonly byte GroupId;
        public readonly GroupType Type;
        public readonly EntityId LeaderId;
        public readonly Vec2 AnchorPosition;
        public readonly GroupDirective ActiveDirective;
        public readonly ushort MemberCount;
        public readonly byte Cohesion; // 0 - 100 group morale/unity

        /// <summary>The group this one belongs to, or 0: an expedition's party is its guild's (Epic 10 G5, D7).</summary>
        public readonly byte ParentGroupId;

        public GroupData(byte groupId, GroupType type, EntityId leaderId,
                         Vec2 anchorPosition, in GroupDirective activeDirective,
                         ushort memberCount, byte cohesion, byte parentGroupId = 0)
        {
            ParentGroupId = parentGroupId;
            GroupId = groupId;
            Type = type;
            LeaderId = leaderId;
            AnchorPosition = anchorPosition;
            ActiveDirective = activeDirective;
            MemberCount = memberCount;
            Cohesion = cohesion;
        }

        public static readonly GroupData Empty = new GroupData(0, GroupType.TemporaryParty, default, Vec2.Zero, GroupDirective.None, 0, 0);

        public bool IsActive => GroupId != 0;

        /// <summary>Led by the player as patron (Epic 10 G4): the patron has no place on the roster, and nothing succeeds it.</summary>
        public bool IsPatronLed => LeaderId == Simpiens.Simulation.WorldRegistry.PlayerEntityId;

        /// <summary>
        /// Whether its standing directive binds a member now (Epic PLACES plan 3, S.1): any active directive does, except a station
        /// crew's, which binds only a hand on shift (<paramref name="onShift"/>, its own station order): a crew of more than one keeps its
        /// order while any hand works, and the hands off shift are free.
        /// </summary>
        public bool DirectiveBinds(uint tick, bool onShift) => ActiveDirective.IsActive(tick) && (Type != GroupType.Workshop || onShift);

        /// <summary>
        /// Whether it is obeyed on trust (Epic 10 G5, D8): a group the player leads as patron, and a station's crew whoever employs it
        /// (Epic PLACES plan 3, S.1, D7). Neither is ever succeeded.
        /// </summary>
        public bool IsEmployer => IsPatronLed || Type == GroupType.Workshop;
    }
}
