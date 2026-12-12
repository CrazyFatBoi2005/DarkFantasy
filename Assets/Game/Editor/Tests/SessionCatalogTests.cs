using System;
using System.Collections.Generic;
using DarkFantasy.Net;
using DarkFantasy.UI;
using NUnit.Framework;
using Unity.Services.Multiplayer;

namespace DarkFantasy.EditorTests
{
    public class SessionCatalogTests
    {
        static Dictionary<string, string> Props(string entry, string version, string host = "Ann", string place = "hub") =>
            new Dictionary<string, string>
            {
                [SessionCatalog.EntryKey] = entry,
                [SessionCatalog.VersionKey] = version,
                [SessionCatalog.HostKey] = host,
                [SessionCatalog.PlaceKey] = place,
            };

        static SessionEntry Room(string id, bool locked, int players, int minutesAgo) => new SessionEntry
        {
            Id = id, Name = id, MaxPlayers = 4, Players = players, Locked = locked,
            Created = new DateTime(2026, 12, 12, 20, 0, 0).AddMinutes(-minutesAgo)
        };

        [Test]
        public void EachEntryPointListsOnlyItsOwnRooms()
        {
            Assert.That(SessionCatalog.EntryValue(SessionEntryPoint.Hub), Is.Not.EqualTo(SessionCatalog.EntryValue(SessionEntryPoint.Farm)));
            Assert.That(SessionCatalog.Matches(Props("hub", "2.1.1+abc"), SessionEntryPoint.Hub, "2.1.1+abc"), Is.True);
            Assert.That(SessionCatalog.Matches(Props("farm", "2.1.1+abc"), SessionEntryPoint.Hub, "2.1.1+abc"), Is.False);
            Assert.That(SessionCatalog.Matches(Props("farm", "2.1.1+abc"), SessionEntryPoint.Farm, "2.1.1+abc"), Is.True);
        }

        [Test]
        public void RoomsFromAnotherBuildOrWithoutPropertiesNeverMatch()
        {
            Assert.That(SessionCatalog.Matches(Props("hub", "2.1.1+old"), SessionEntryPoint.Hub, "2.1.1+new"), Is.False);
            Assert.That(SessionCatalog.Matches(new Dictionary<string, string>(), SessionEntryPoint.Hub, "2.1.1"), Is.False);
            Assert.That(SessionCatalog.Matches(null, SessionEntryPoint.Hub, "2.1.1"), Is.False);
        }

        [TestCase("2.1.1", "abc1234def567890", "2.1.1+abc1234def56")]
        [TestCase("2.1.1", "", "2.1.1")]
        [TestCase(" 2.1.1 ", " abc ", "2.1.1+abc")]
        [TestCase("", null, "0")]
        public void VersionJoinsApplicationVersionAndCommit(string version, string commit, string expected) =>
            Assert.That(SessionVersion.Compose(version, commit), Is.EqualTo(expected));

        [Test]
        public void JoinableRoomsComeFirstThenNewest()
        {
            var rooms = new List<SessionEntry>
            {
                Room("closed-new", true, 2, 0),
                Room("old", false, 1, 30),
                Room("new", false, 3, 1),
                Room("full", false, 4, 2),
            };
            SessionCatalog.Sort(rooms);
            Assert.That(rooms.ConvertAll(r => r.Id), Is.EqualTo(new[] { "new", "old", "closed-new", "full" }));
        }

        [Test]
        public void EntryCountsPlayersFromFreeSlotsAndReadsProperties()
        {
            var entry = SessionCatalog.Entry("id1", "Night crew", 4, 1, false, DateTime.MinValue, Props("hub", "v", "Bob", "maze"));
            Assert.That(entry.Players, Is.EqualTo(3));
            Assert.That(entry.MaxPlayers, Is.EqualTo(4));
            Assert.That(entry.Host, Is.EqualTo("Bob"));
            Assert.That(entry.Place, Is.EqualTo("maze"));
            Assert.That(entry.Joinable, Is.True);

            var odd = SessionCatalog.Entry("id2", "", 4, 9, true, DateTime.MinValue, null);
            Assert.That(odd.Players, Is.EqualTo(0), "Slots above the maximum never produce negative players.");
            Assert.That(odd.Name, Is.EqualTo("Room"), "A nameless room without host falls back to a neutral name.");
            Assert.That(odd.Joinable, Is.False);
        }

        [Test]
        public void RoomNamesAreTrimmedCleanedAndCapped()
        {
            Assert.That(SessionCatalog.CleanRoomName("  Crypt\nrun ", "Ann"), Is.EqualTo("Crypt run"));
            Assert.That(SessionCatalog.CleanRoomName("   ", "Ann"), Is.EqualTo("Ann"));
            Assert.That(SessionCatalog.CleanRoomName(new string('x', 80), "Ann").Length, Is.EqualTo(SessionCatalog.MaxRoomNameChars));
        }

        [TestCase("Lobby", SessionEntryPoint.Hub, "hub")]
        [TestCase("PortalFloor", SessionEntryPoint.Hub, "hub")]
        [TestCase("Maze", SessionEntryPoint.Hub, "maze")]
        [TestCase("FranksConveyor", SessionEntryPoint.Farm, "farm")]
        [TestCase("SomeLab", SessionEntryPoint.Farm, "farm")]
        public void PlaceFollowsTheHostScene(string scene, SessionEntryPoint entry, string expected) =>
            Assert.That(SessionCatalog.PlaceFor(scene, entry), Is.EqualTo(expected));

        [Test]
        public void RowStateMarksClosedAndFullRooms()
        {
            Assert.That(UiSessionRow.StateLabel(Room("a", true, 1, 0), true), Is.EqualTo("ЗАКРЫТА"));
            Assert.That(UiSessionRow.StateLabel(Room("a", false, 4, 0), false), Is.EqualTo("FULL"));
            Assert.That(UiSessionRow.StateLabel(Room("a", false, 2, 0), false), Is.EqualTo(""));
        }

        [Test]
        public void ListMessageExplainsEachEmptyState()
        {
            Assert.That(SessionBrowser.Message(SessionLauncher.BrowseState.Loading, 0, false), Does.Contain("Looking"));
            Assert.That(SessionBrowser.Message(SessionLauncher.BrowseState.Ready, 0, true), Does.Contain("Открытых комнат нет"));
            Assert.That(SessionBrowser.Message(SessionLauncher.BrowseState.Failed, 0, false), Does.Contain("unavailable"));
            Assert.That(SessionBrowser.Message(SessionLauncher.BrowseState.Ready, 2, false), Is.Empty);
        }

        [Test]
        public void MissingOrForbiddenRoomsReadAsUnavailable()
        {
            Assert.That(SessionLauncher.IsUnavailable(SessionError.SessionNotFound), Is.True);
            Assert.That(SessionLauncher.IsUnavailable(SessionError.SessionDeleted), Is.True);
            Assert.That(SessionLauncher.IsUnavailable(SessionError.RateLimitExceeded), Is.False);
        }
    }
}
