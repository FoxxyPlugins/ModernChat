using ModernChat.Core;

public class PlayerActionTests
{
    private static readonly PlayerId Nell = new("Nell Ashdown", "Cactuar"), Bram = new("Bram Holt", "Siren");
    private static readonly DateTime Now = new(2026, 12, 28, 1, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Someone_counts_as_here_only_when_seen_since_entering_the_zone()
    {
        var ids = new CharacterIds();
        ids.Learn(Nell, 7, Now);
        ids.Enter(Now.AddMinutes(1));
        Assert.Equal(7ul, ids.Of(Nell));
        Assert.Equal(0ul, ids.Here(Nell));
        ids.Learn(Nell, 7, Now.AddMinutes(2));
        Assert.Equal(7ul, ids.Here(Nell));
        // The friend list doesn't say when, and takes nothing back.
        ids.Learn(Nell, 7);
        Assert.Equal(7ul, ids.Here(Nell));
        ids.Learn(Bram, 9);
        Assert.Equal(9ul, ids.Of(Bram));
        Assert.Equal(0ul, ids.Here(Bram));
    }

    [Fact]
    public void Nobody_is_here_before_a_zone_is_known_or_without_a_number()
    {
        var ids = new CharacterIds();
        ids.Learn(Nell, 7, Now);
        Assert.Equal(0ul, ids.Here(Nell));
        ids.Enter(Now);
        ids.Learn(Bram, 0, Now);
        Assert.Equal(0ul, ids.Of(Bram));
        ids.Clear();
        Assert.Equal(0ul, ids.Of(Nell));
    }

    [Theory]
    [InlineData(41, true), InlineData(48, true), InlineData(53, true), InlineData(61, true)]
    [InlineData(1, false), InlineData(3, false), InlineData(47, false), InlineData(60, false)]
    public void Field_zones(uint use, bool field) => Assert.Equal(field, FieldZones.Is(use));

    [Fact]
    public void The_party_can_only_be_changed_by_its_leader()
    {
        var alone = new PlayerSituation();
        var member = new PlayerSituation { Grouped = true, InParty = true };
        var leader = member with { Leader = true };
        Assert.Null(PlayerActions.Blocked(PlayerAction.Invite, alone));
        Assert.Null(PlayerActions.Blocked(PlayerAction.Invite, leader with { InParty = false }));
        Assert.NotNull(PlayerActions.Blocked(PlayerAction.Invite, leader));
        Assert.NotNull(PlayerActions.Blocked(PlayerAction.Invite, member with { InParty = false }));
        foreach (var action in (PlayerAction[])[PlayerAction.Promote, PlayerAction.Kick])
        {
            Assert.NotNull(PlayerActions.Blocked(action, alone));
            Assert.NotNull(PlayerActions.Blocked(action, member));
            Assert.NotNull(PlayerActions.Blocked(action, leader with { Duty = true }));
            Assert.Null(PlayerActions.Blocked(action, leader));
        }
    }

    [Fact]
    public void Friends_plates_and_the_blacklist()
    {
        Assert.NotNull(PlayerActions.Blocked(PlayerAction.AddFriend, new() { Friend = true }));
        Assert.Null(PlayerActions.Blocked(PlayerAction.AddFriend, new()));
        Assert.NotNull(PlayerActions.Blocked(PlayerAction.Blacklist, new() { Lists = false }));
        Assert.Null(PlayerActions.Blocked(PlayerAction.Blacklist, new() { Duty = true }));
        Assert.NotNull(PlayerActions.Blocked(PlayerAction.Plate, new()));
        Assert.Null(PlayerActions.Blocked(PlayerAction.Plate, new() { Known = true }));
        Assert.NotNull(PlayerActions.Blocked(PlayerAction.Invite, new() { FieldZone = true }));
    }
}
