namespace Hawkeye.Core.Models
{
    public class SkillCastEvent
    {
        public required int EntityId { get; init; }
        public required int SkillId { get; init; }
        public required string Name { get; init; }
        public required string? IconUrl { get; init; }
        public required TimeSpan Cd { get; init; }
        /// <summary>A skill with charges (v0.2.74): how many are left after this cast. Null for any other skill.</summary>
        public int? ChargesLeft { get; init; }
        /// <summary>A skill with charges: how long until the next one comes back.</summary>
        public TimeSpan? NextCharge { get; init; }
    }
 
}
