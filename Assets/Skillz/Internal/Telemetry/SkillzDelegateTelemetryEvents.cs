namespace SkillzSDK.Telemetry
{
    /// <summary>
    /// Observability event names emitted by SkillzDelegate
    /// </summary>
    internal static class SkillzDelegateTelemetryEvents
    {
        public const string MatchWillBegin        = "unity_delegate_match_will_begin";
        public const string SkillzWillExit        = "unity_delegate_skillz_will_exit";
        public const string ProgressionRoomEntered = "unity_delegate_progression_room_entered";
        public const string TutorialScreenEntered = "unity_delegate_tutorial_screen_entered";
        public const string EventReceived         = "unity_delegate_event_received";
        public const string NpuConversion         = "unity_delegate_npu_conversion";
        public const string MemoryWarning         = "unity_delegate_memory_warning";
    }
}
