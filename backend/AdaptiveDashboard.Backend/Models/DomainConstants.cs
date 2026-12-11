namespace AdaptiveDashboard.Backend.Models;

public static class RoleCodes
{
    public const string Admin = "ADMIN";
    public const string Leadership = "LEADERSHIP";
    public const string Lecturer = "LECTURER";
    public const string Student = "STUDENT";

    public static readonly string[] All = [Admin, Leadership, Lecturer, Student];
    public static readonly string[] BusinessRoles = [Leadership, Lecturer, Student];
}

public static class AccountStatuses
{
    public const string Active = "ACTIVE";
    public const string PendingActivation = "PENDING_ACTIVATION";
    public const string Invited = "INVITED";
    public const string Locked = "LOCKED";
    public const string DemoDisabled = "DEMO_DISABLED";

    public static readonly string[] All = [Active, PendingActivation, Invited, Locked, DemoDisabled];
}

public static class DashboardModes
{
    public const string D0Fixed = "D0";
    public const string D1RoleBased = "D1";
    public const string D2RoleAndBehavior = "D2";

    public static readonly string[] All = [D0Fixed, D1RoleBased, D2RoleAndBehavior];
}

public static class ExperimentConditions
{
    public const string D0 = "D0";
    public const string D1 = "D1";
    public const string D2 = "D2";
    public const string D2Off = "D2_OFF";
    public const string D2On = "D2_ON";

    public static readonly string[] LegacyThree = [D0, D1, D2];
    public static readonly string[] WithinSubjectsFour = [D0, D1, D2Off, D2On];
    public static readonly string[] AllValid = [D0, D1, D2, D2Off, D2On];
}

public static class ExperimentD2Stages
{
    public const string Learning = "LEARNING";
    public const string Evaluation = "EVALUATION";

    public static readonly string[] All = [Learning, Evaluation];
}

public static class D2ExplanationOrders
{
    public const string OffFirst = "OFF_FIRST";
    public const string OnFirst = "ON_FIRST";

    public static readonly string[] All = [OffFirst, OnFirst];
}

public static class WidgetStatuses
{
    public const string Active = "ACTIVE";
    public const string Inactive = "INACTIVE";
    public const string Deprecated = "DEPRECATED";

    public static readonly string[] All = [Active, Inactive, Deprecated];
}

public static class InteractionActionTypes
{
    public const string View = "VIEW";
    public const string Click = "CLICK";
    public const string Filter = "FILTER";
    public const string Search = "SEARCH";
    public const string Pin = "PIN";
    public const string Hide = "HIDE";
    public const string Move = "MOVE";
    public const string Resize = "RESIZE";
    public const string Like = "LIKE";
    public const string Dislike = "DISLIKE";

    public static readonly string[] All =
    [
        View, Click, Filter, Search, Pin, Hide, Move, Resize, Like, Dislike
    ];
}

public static class WidgetFeedbackTypes
{
    public const string Like = "LIKE";
    public const string Dislike = "DISLIKE";
    public const string Rating = "RATING";
    public const string Reset = "RESET";

    public static readonly string[] All = [Like, Dislike, Rating, Reset];
}

public static class LayoutTriggerSources
{
    public const string SystemDefault = "SYSTEM_DEFAULT";
    public const string RoleTemplate = "ROLE_TEMPLATE";
    public const string UserManual = "USER_MANUAL";
    public const string AiAdaptation = "AI_ADAPTATION";
    public const string Rollback = "ROLLBACK";

    public static readonly string[] All =
    [
        SystemDefault, RoleTemplate, UserManual, AiAdaptation, Rollback
    ];
}

public static class RecommendationModels
{
    public const string PopularityBased = "PopularityBased";
    public const string RoleBased = "RoleBased";
    public const string HybridWeightedRanking = "HybridWeightedRanking";
    public const string RecencyAwareRanking = "RecencyAwareRanking";

    // Legacy model identifiers retained strictly for backward-compatible reading of historical DB records
    // and existing schema check constraints. Do NOT assign these to new ranking runs.
    public const string Gru4Rec = "GRU4Rec";
    public const string SasRec = "SASRec";
    public const string RoleAwareSasRec = "RoleAwareSASRec";

    public static readonly string[] Active =
    [
        PopularityBased, RoleBased, HybridWeightedRanking, RecencyAwareRanking
    ];

    public static readonly string[] All =
    [
        PopularityBased, RoleBased, HybridWeightedRanking, RecencyAwareRanking, Gru4Rec, SasRec, RoleAwareSasRec
    ];
}

public static class RecommendationStatuses
{
    public const string Pending = "PENDING";
    public const string Accepted = "ACCEPTED";
    public const string Rejected = "REJECTED";
    public const string Ignored = "IGNORED";

    public static readonly string[] All = [Pending, Accepted, Rejected, Ignored];
}

public static class RecommendationFeedbackActions
{
    public const string Accepted = "ACCEPTED";
    public const string Rejected = "REJECTED";
    public const string Ignored = "IGNORED";
    public const string Undo = "UNDO";
    public const string Evaluated = "EVALUATED";

    public static readonly string[] All = [Accepted, Rejected, Ignored, Undo, Evaluated];
}

public static class ExperimentPhases
{
    public const string Pilot = "PILOT";
    public const string Main = "MAIN";

    public static readonly string[] All = [Pilot, Main];
}

public static class ExperimentSessionStatuses
{
    public const string InProgress = "IN_PROGRESS";
    public const string Completed = "COMPLETED";
    public const string Aborted = "ABORTED";

    public static readonly string[] All = [InProgress, Completed, Aborted];
}

public static class TaskDifficultyLevels
{
    public const string Easy = "EASY";
    public const string Medium = "MEDIUM";
    public const string Hard = "HARD";

    public static readonly string[] All = [Easy, Medium, Hard];
}

public static class TaskAnswerValidationTypes
{
    public const string None = "NONE";
    public const string MultipleChoice = "MULTIPLE_CHOICE";
    public const string NumericExact = "NUMERIC_EXACT";
    public const string NumericTolerance = "NUMERIC_TOLERANCE";
    public const string TextNormalized = "TEXT_NORMALIZED";

    public static readonly string[] All = [None, MultipleChoice, NumericExact, NumericTolerance, TextNormalized];
}

public static class AcademicStatuses
{
    public const string Normal = "NORMAL";
    public const string Warning = "WARNING";
    public const string Honors = "HONORS";

    public static readonly string[] All = [Normal, Warning, Honors];
}

public static class GradeSubmissionStatuses
{
    public const string Pending = "PENDING";
    public const string Submitted = "SUBMITTED";
    public const string Late = "LATE";
    public const string Graded = "GRADED";

    public static readonly string[] All = [Pending, Submitted, Late, Graded];
}
