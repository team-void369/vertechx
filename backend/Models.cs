using System;
using System.Collections.Generic;

namespace GhostPapers
{
    public class UserAccount
    {
        public string UserId { get; set; }
        public string Username { get; set; }
        public string Email { get; set; }
        public string PasswordHash { get; set; }
        public string Role { get; set; } // organiser, setter, trustee, student
        public string DisplayName { get; set; }
        public string SetterId { get; set; }
        public string CenterId { get; set; }
        public string ExamId { get; set; }
        public int TrusteeIndex { get; set; } // 1..5 for trustees
        public string StudentRoll { get; set; }
    }

    public class SessionInfo
    {
        public string Token { get; set; }
        public string UserId { get; set; }
        public string Role { get; set; }
        public string DisplayName { get; set; }
        public string SetterId { get; set; }
        public string CenterId { get; set; }
        public string ExamId { get; set; }
        public int TrusteeIndex { get; set; }
        public long ExpiresUnix { get; set; }
    }

    public class SetterProfile
    {
        public string SetterId { get; set; }
        public string Name { get; set; }
        public string Institution { get; set; }
        public string Specialty { get; set; }
        public int MaxQuestions { get; set; }
        public string PublicKeyFingerprint { get; set; }
        public string LoginUsername { get; set; }
        public string IssuedPassword { get; set; }
    }

    public class QuestionItem
    {
        public string QuestionId { get; set; }
        public string RepoId { get; set; }
        public string Branch { get; set; }
        public string SetterId { get; set; }
        public string Topic { get; set; }
        public string Difficulty { get; set; } // Easy, Medium, Hard
        public int Marks { get; set; } // Always 1
        public string Stem { get; set; }
        public List<string> Options { get; set; }
        public int CorrectOptionIndex { get; set; }
        public string Explanation { get; set; }
        public string ContentHash { get; set; }
        public int Version { get; set; }
        public bool IsRetired { get; set; }
        public string UpdatedAt { get; set; }

        public QuestionItem Clone(string targetBranch)
        {
            var copy = new QuestionItem();
            copy.QuestionId = this.QuestionId;
            copy.RepoId = this.RepoId;
            copy.Branch = targetBranch ?? this.Branch;
            copy.SetterId = this.SetterId;
            copy.Topic = this.Topic;
            copy.Difficulty = this.Difficulty;
            copy.Marks = this.Marks;
            copy.Stem = this.Stem;
            copy.Options = this.Options != null ? new List<string>(this.Options) : new List<string>();
            copy.CorrectOptionIndex = this.CorrectOptionIndex;
            copy.Explanation = this.Explanation;
            copy.ContentHash = this.ContentHash;
            copy.Version = this.Version;
            copy.IsRetired = this.IsRetired;
            copy.UpdatedAt = this.UpdatedAt;
            return copy;
        }
    }

    public class DiffEntry
    {
        public string QuestionId { get; set; }
        public string Action { get; set; } // ADD, EDIT, RETIRE, MERGE
        public string Topic { get; set; }
        public string Summary { get; set; }
        public string BeforeJson { get; set; }
        public string AfterJson { get; set; }
    }

    public class CommitRecord
    {
        public int Seq { get; set; }
        public string CommitHash { get; set; }
        public string ParentHash { get; set; }
        public string RepoId { get; set; }
        public string Branch { get; set; }
        public string AuthorId { get; set; }
        public string AuthorName { get; set; }
        public string AuthorRole { get; set; }
        public string Timestamp { get; set; }
        public string Message { get; set; }
        public List<DiffEntry> Diffs { get; set; }
    }

    public class PullRequestRecord
    {
        public string PrId { get; set; }
        public string RepoId { get; set; }
        public string SourceBranch { get; set; }
        public string TargetBranch { get; set; }
        public string AuthorId { get; set; }
        public string AuthorName { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Status { get; set; } // OPEN, MERGED, REJECTED
        public string CreatedAt { get; set; }
        public string ReviewedBy { get; set; }
        public string ReviewedAt { get; set; }
        public List<string> QuestionIds { get; set; }
        public List<DiffEntry> Diffs { get; set; }
    }

    public class ExamRepository
    {
        public string RepoId { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string LockState { get; set; } // UNLOCKED_DRAFT, FROZEN_FOR_GENERATION, GENERATED_SEALED, RELEASE_ACTIVE
        public List<string> Branches { get; set; }
        public string DefaultBranch { get; set; }
        public long ReleaseWindowStartUnix { get; set; }
        public long ReleaseWindowEndUnix { get; set; }
        public int DurationMinutes { get; set; }
        public int TotalCenters { get; set; }
        public int OnlineCenters { get; set; }
        public int OfflineCenters { get; set; }
        public int QuestionsPerPaper { get; set; }
        public int TopicCount { get; set; }
        public int SetterCount { get; set; }
        public int MaxQuestionsPerSetter { get; set; }
        public int MaxFromSameSetterInPaper { get; set; }
        public string ExamAccessCode { get; set; }
        public bool SeededInitialPool { get; set; }
        public List<string> CollaboratorSetterIds { get; set; }
        public string CreatedAt { get; set; }
        public string LastGeneratedAt { get; set; }
        public GenerationReport LastGenerationReport { get; set; }
    }

    public class TrusteeShareRecord
    {
        public int TrusteeIndex { get; set; } // 1..5
        public string TrusteeId { get; set; }
        public string TrusteeName { get; set; }
        public string LoginUsername { get; set; }
        public string IssuedPassword { get; set; }
        public string ShareToken { get; set; }
        public string ShareHash { get; set; }
        public bool Submitted { get; set; }
        public string SubmittedAt { get; set; }
    }

    public class ExamCenter
    {
        public string CenterId { get; set; }
        public int CenterNumber { get; set; } // 1..500
        public string Name { get; set; }
        public string City { get; set; }
        public string Region { get; set; }
        public string ConnectivityMode { get; set; } // ONLINE, OFFLINE
        public int Capacity { get; set; }
        public string CenterPasscode { get; set; } // Demo credential for testing
        public string CenterPasscodeHash { get; set; }
        public List<TrusteeShareRecord> Trustees { get; set; }
        public string LockStatus { get; set; } // UNGENERATED, LOCKED, QUORUM_PARTIAL, RELEASED
        public int SharesSubmittedCount { get; set; }
        public string ReleasedAt { get; set; }
        public string ReleasedMode { get; set; } // ONLINE_QUORUM, OFFLINE_PAYLOAD_QUORUM
    }

    public class CenterPaperAssignment
    {
        public string RepoId { get; set; }
        public string CenterId { get; set; }
        public int CenterNumber { get; set; }
        public List<string> OrderedQuestionIds { get; set; }
        public Dictionary<string, int> TopicCounts { get; set; }
        public Dictionary<string, int> DifficultyCounts { get; set; }
        public int MaxSetterCount { get; set; }
        public string TopSetterId { get; set; }
        public string PaperDigest { get; set; }
        public string AssignmentSignature { get; set; }
        public string KeyHash { get; set; }
        public string EncryptedIvBase64 { get; set; }
        public string EncryptedCipherBase64 { get; set; }
        public string EncryptedHmacBase64 { get; set; }
        public string OfflinePayload { get; set; }
        public int OfflinePayloadBytes { get; set; }
        public int OfflineRawBytes { get; set; }
        public string GeneratedAt { get; set; }
        public bool TamperVerified { get; set; }
    }

    public class GenerationDiagnostics
    {
        public string Status { get; set; } // OPTIMAL, WARNING_TIGHT_CONSTRAINTS, INFEASIBLE
        public int TotalCentersGenerated { get; set; }
        public int TotalQuestionsPool { get; set; }
        public int ExpectedTopicCount { get; set; }
        public int ExpectedPerTopic { get; set; }
        public int MaxAllowedPerSetter { get; set; }
        public int ObservedMaxPerSetter { get; set; }
        public double AvgEasyPerPaper { get; set; }
        public double AvgMediumPerPaper { get; set; }
        public double AvgHardPerPaper { get; set; }
        public int MaxDifficultyDeviation { get; set; }
        public double AvgPairwiseOverlapPct { get; set; }
        public int OfflineCentersCount { get; set; }
        public int OnlineCentersCount { get; set; }
        public int MaxOfflinePayloadBytes { get; set; }
        public long GenerationDurationMs { get; set; }
        public List<string> Warnings { get; set; }
    }

    public class GenerationReport
    {
        public string RepoId { get; set; }
        public string Branch { get; set; }
        public string Seed { get; set; }
        public string GeneratedAt { get; set; }
        public GenerationDiagnostics Diagnostics { get; set; }
    }

    public class StudentSubmission
    {
        public string ReceiptId { get; set; }
        public string StudentId { get; set; }
        public string StudentName { get; set; }
        public string RepoId { get; set; }
        public string CenterId { get; set; }
        public int TotalQuestions { get; set; }
        public int AnsweredCount { get; set; }
        public int Score { get; set; }
        public int MaxScore { get; set; }
        public string AnswerDigest { get; set; }
        public string ReceiptSignature { get; set; }
        public string SubmittedAt { get; set; }
    }

    public class MatchedLeakItem
    {
        public int InputIndex { get; set; }
        public string InputSnippet { get; set; }
        public string MatchClassification { get; set; } // EXACT_BANK_MATCH, MODIFIED_MATCH, UNMATCHED_OR_FABRICATED
        public string MatchedQuestionId { get; set; }
        public string MatchedTopic { get; set; }
        public string MatchedSetterId { get; set; }
        public string OriginalStem { get; set; }
        public double SimilarityScore { get; set; }
        public int CenterFrequency { get; set; }
        public double ForensicWeight { get; set; }
    }

    public class SuspectCenterResult
    {
        public int Rank { get; set; }
        public string CenterId { get; set; }
        public string CenterName { get; set; }
        public string ConnectivityMode { get; set; }
        public string LockStatus { get; set; }
        public double AttributionScore { get; set; } // 0..100 normalized
        public double RawIdfScore { get; set; }
        public int ExactMatches { get; set; }
        public int ModifiedMatches { get; set; }
        public int TotalMatched { get; set; }
        public double CoverageRatio { get; set; }
        public double OrderingCorrelation { get; set; } // -1..1
        public bool AssignmentSignatureValid { get; set; }
        public List<string> MatchedQuestionIds { get; set; }
        public string EvidenceSummary { get; set; }
    }

    public class LeakAnalysisResult
    {
        public string AnalysisId { get; set; }
        public string RepoId { get; set; }
        public int ParsedItemCount { get; set; }
        public int ExactMatchCount { get; set; }
        public int ModifiedMatchCount { get; set; }
        public int FabricatedOrUnmatchedCount { get; set; }
        public string ConfidenceLevel { get; set; } // HIGH, MODERATE, LOW_OR_AMBIGUOUS, INSUFFICIENT_OR_FABRICATED
        public string AttributionVerdict { get; set; }
        public bool MultiCenterCollusionDetected { get; set; }
        public string CollusionSummary { get; set; }
        public List<string> UncertaintyNotes { get; set; }
        public List<SuspectCenterResult> SuspectCenters { get; set; }
        public List<MatchedLeakItem> ItemBreakdown { get; set; }
        public string AnalyzedAt { get; set; }
    }

    public class AccessRequestRecord
    {
        public string RequestId { get; set; }
        public string Role { get; set; } // student, setter
        public string FullName { get; set; }
        public string PreferredUsername { get; set; }
        public string Email { get; set; }
        public string ExamId { get; set; }
        public string CenterId { get; set; }
        public string Status { get; set; } // PENDING, APPROVED, REJECTED
        public string RequestedAt { get; set; }
        public string ReviewedBy { get; set; }
        public string ReviewedAt { get; set; }
        public string IssuedUsername { get; set; }
        public string IssuedPassword { get; set; }
    }

    public class EmailDispatchRecord
    {
        public string MailId { get; set; }
        public string ToEmail { get; set; }
        public string RecipientName { get; set; }
        public string Role { get; set; }
        public string ExamId { get; set; }
        public string Subject { get; set; }
        public string Body { get; set; }
        public string DeliveryMode { get; set; }
        public string SentAt { get; set; }
    }
}
