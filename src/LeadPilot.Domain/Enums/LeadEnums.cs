namespace LeadPilot.Domain.Enums;

public enum LeadStatus
{
    NewLead = 0,
    Approved = 1,
    ConnectionRequestSent = 2,
    Connected = 3,
    MessageSent = 4,
    Replied = 5,
    FollowUpRequired = 6,
    Interested = 7,
    MeetingScheduled = 8,
    Converted = 9,
    Rejected = 10
}

public enum LinkedInUrlType
{
    Invalid = 0,
    Profile = 1,
    Company = 2,
    Post = 3
}

public enum DiscoverySourceType
{
    ManualIntake = 0,
    BulkImport = 1,
    ScheduledQueue = 2,
    OfficialLinkedInApi = 3
}

public enum AiProviderType
{
    LocalHeuristic = 0,
    OpenAI = 1,
    Gemini = 2,
    Anthropic = 3,
    Ollama = 4
}

public enum QueueItemStatus
{
    Pending = 0,
    Processed = 1,
    Rejected = 2,
    Duplicate = 3,
    Failed = 4
}

public enum DiscoveryRunStatus
{
    Running = 0,
    Completed = 1,
    CompletedWithWarnings = 2,
    Failed = 3
}
