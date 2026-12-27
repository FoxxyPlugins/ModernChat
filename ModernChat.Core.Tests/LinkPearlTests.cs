using ModernChat.Core;

public class LinkPearlTests
{
    /// <summary>The part of Aetherphone's settings that matters here, with what they start as.</summary>
    private class Phone
    {
        public bool LinkpearlNotificationsPaused { get; set; }
        public bool LinkpearlPopoutTells { get; set; } = true;
        public bool LinkpearlHideHandledFromGameChat { get; set; }
        public bool LinkpearlHotkeyEnabled { get; set; }
        public bool LinkpearlContextMenu { get; set; }
        public int Saved;
        public void Save() => Saved++;
    }

    private sealed class PhoneWithBadge : Phone
    {
        public Dictionary<string, bool> Badges = [];
        public bool IsAppBadgeEnabled(string app) => Badges.GetValueOrDefault(app, true);
        public void SetAppBadgeEnabled(string app, bool on) => Badges[app] = on;
    }

    private static readonly Dictionary<string, bool> None = [];

    [Fact]
    public void Off_and_on_again_gives_back_what_was_there()
    {
        var phone = new PhoneWithBadge { LinkpearlHotkeyEnabled = true, LinkpearlHideHandledFromGameChat = true };
        Dictionary<string, bool> before = [];
        Assert.False(LinkPearl.IsOff(phone));
        Assert.True(LinkPearl.Set(phone, true, before));
        Assert.True(LinkPearl.IsOff(phone));
        Assert.Equal((true, false, false, false, false), (phone.LinkpearlNotificationsPaused, phone.LinkpearlPopoutTells, phone.LinkpearlHideHandledFromGameChat, phone.LinkpearlHotkeyEnabled, phone.Badges["messages"]));
        Assert.Equal(1, phone.Saved);

        Assert.True(LinkPearl.Set(phone, false, before));
        Assert.Equal((false, true, true, true, true), (phone.LinkpearlNotificationsPaused, phone.LinkpearlPopoutTells, phone.LinkpearlHideHandledFromGameChat, phone.LinkpearlHotkeyEnabled, phone.Badges["messages"]));
        Assert.False(phone.LinkpearlContextMenu);
        Assert.Empty(before);
    }

    [Fact]
    public void Changed_in_the_phone_in_between_it_can_be_turned_off_again_without_losing_the_rest()
    {
        var phone = new Phone { LinkpearlHotkeyEnabled = true };
        Dictionary<string, bool> before = [];
        LinkPearl.Set(phone, true, before);
        phone.LinkpearlNotificationsPaused = false;
        Assert.False(LinkPearl.IsOff(phone));
        LinkPearl.Set(phone, true, before);
        LinkPearl.Set(phone, false, before);
        Assert.Equal((false, true, true), (phone.LinkpearlNotificationsPaused, phone.LinkpearlPopoutTells, phone.LinkpearlHotkeyEnabled));
    }

    [Fact]
    public void Silenced_by_hand_the_switch_shows_it_and_still_turns_it_back_on()
    {
        var phone = new Phone { LinkpearlNotificationsPaused = true, LinkpearlPopoutTells = false };
        Assert.True(LinkPearl.IsOff(phone));
        LinkPearl.Set(phone, false, []);
        Assert.False(LinkPearl.IsOff(phone));
        Assert.Equal((false, false), (phone.LinkpearlNotificationsPaused, phone.LinkpearlPopoutTells));
    }

    [Fact]
    public void Settings_that_are_not_the_known_ones_are_left_alone()
    {
        var other = new { LinkpearlNotificationsPaused = false };
        Assert.Null(LinkPearl.IsOff(other));
        Assert.False(LinkPearl.Set(other, true, None));
        Assert.Empty(None);
    }
}
