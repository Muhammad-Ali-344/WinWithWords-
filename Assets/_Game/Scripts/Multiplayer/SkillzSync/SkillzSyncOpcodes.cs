namespace WinWithWords.Multiplayer.SkillzSync
{
    /// <summary>
    /// Skillz Sync Server SDK (v1.4.x) reserved opcodes (0..12) and Win With Words custom opcodes (13..14).
    /// Must stay aligned with Server/WinWithWordsSyncServer/winwithwords_sync_server/generated/flatbuffers/*.fbs.
    /// </summary>
    public enum SkillzSyncOpcode : short
    {
        Invalid = 0,
        Connect = 1,
        KeepAlive = 2,
        ForfeitMatch = 3,
        AppPaused = 4,
        AppResumed = 5,
        MatchSuccess = 6,
        OpponentPaused = 7,
        OpponentResumed = 8,
        OpponentConnectionStatus = 9,
        PlayerReconnected = 10,
        MatchOver = 11,
        Chat = 12,

        // Win With Words custom authoritative protocol opcodes
        ClientEvent = 13,
        ServerEvent = 14
    }
}
