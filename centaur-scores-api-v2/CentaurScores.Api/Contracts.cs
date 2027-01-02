using CentaurScores.Api.Domain;

namespace CentaurScores.Api.Contracts;

public sealed record ApiError(string Code, string Message);
public sealed record LoginRequest(string Username, string Password);
public sealed record SelectTenantRequest(Guid TenantId);
public sealed record TenantAccessView(Guid TenantId, string TenantName, string? LogoUrl, string Authorization, Guid? ParentTenantId, string? ParentTenantName);
public sealed record CreateTenantRequest(string Name, string? LogoUrl, Guid? ParentTenantId, string? DefaultNarrowcastScope = null);
public sealed record UpdateDefaultNarrowcastScopeRequest(string? DefaultNarrowcastScope);
public sealed record DefaultScopeSettings(string? TenantValue, string EffectiveValue);
public sealed record UpdateScorekeeperBaseUrlRequest(string? ScorekeeperBaseUrl);
public sealed record ScopeConflictSummary(Guid TenantId, string TenantName, string Scope, int MatchCount);
public sealed record UpdateAccountRequest(string Username, string? Password, string? DisplayName, string? Email, string? Authorization);
public sealed record UpdateProfileRequest(string? DisplayName, string? Email);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public sealed record CreateCategoryRequest(string Name);
public sealed record UpdateCategoryRequest(string Name, string? ApiName = null);
public sealed record CreateCategoryValueRequest(int ValueId, string Name);
public sealed record UpdateCategoryValueRequest(string Name);
// External results endpoint (POST api/matches/find). Only date and starttime are part of the contract;
// any other body property is ignored on deserialization and never read.
public sealed record FindMatchRequest(string? Date, string? Starttime);
// Results rows are dictionaries because the category properties are dynamic (API name or category name).
public sealed record FoundMatch(string Description, string Date, string? ShortCode, IReadOnlyList<Dictionary<string, object?>> Results);
public sealed record CreateParticipantListRequest(string Name, bool IsActive);
public sealed record CreateParticipantRequest(string LastName, string FullName, string? FederationNumber, Dictionary<Guid, int> Categories, bool IsActive = true);
public sealed record ImportParticipantListResult(int Created, int Updated, IReadOnlyList<string> Warnings);
public sealed record ParticipantListSummary(Guid Id, Guid TenantId, string Name, bool IsActive, int MemberCount, int ActiveMemberCount);
public sealed record CreateTemplateRequest(string Name, Guid? ParticipantListId, bool AllowFreeParticipants = true, string DeviceSelectionMode = "list-and-free", string SignatureMode = "none", string ConfigurationJson = "", string? PersonalBestClassifier = null);
public sealed record CreateMatchRequest(string Name, DateOnly Date, string? ShortCode, bool IsOpen, Guid? ParticipantListId, string DeviceSelectionMode, int Ends, int ArrowsPerEnd, int? GroupEnds, bool AllowFreeParticipants = true, string KeyboardJson = "", string ScoringRulesJson = "[]", string? PersonalBestClassifier = null, string SignatureMode = "none");
// Metadata-only update: open/closed state is deliberately not part of it (see SetMatchOpenRequest), so a
// stale edit form can never flip a match's active state or trigger personal-best registration.
public sealed record UpdateMatchRequest(string Name, DateOnly Date, string? ShortCode, Guid? ParticipantListId, string DeviceSelectionMode, int Ends, int ArrowsPerEnd, int? GroupEnds, bool AllowFreeParticipants = true, string KeyboardJson = "", string ScoringRulesJson = "[]", string? PersonalBestClassifier = null, string SignatureMode = "none");
public sealed record SetMatchOpenRequest(bool IsOpen);
public sealed record MatchListItem(Guid Id, Guid TenantId, string Name, DateOnly Date, string? ShortCode, bool IsOpen, Guid? ParticipantListId, string DeviceSelectionMode, string SignatureMode, int Ends, int ArrowsPerEnd, int? GroupEnds, bool AllowFreeParticipants, string KeyboardJson, string ScoringRulesJson, int ParticipantCount, int UnlistedParticipantCount, IReadOnlyList<LiveScoreScope> LiveScopes);
public sealed record CreateMatchParticipantRequest(Guid? ParticipantListMemberId, string LastName, string FullName, string? FederationNumber, Dictionary<Guid, int> Categories);
public sealed record EnterScoreRequest(int End, int Arrow, string KeyId, int Value);
public sealed record SignParticipantRequest(string? ArcherSignatureDataUrl, string? MarkerSignatureDataUrl);
public sealed record MatchParticipantSignatureResponse(Guid MatchParticipantId, string? ArcherSignatureDataUrl, string? MarkerSignatureDataUrl);
public sealed record CreateDeviceRequest(string Name);
public sealed record AssignParticipantDeviceRequest(Guid? DeviceId);
public sealed record UpdateParticipantLaneRequest(string? Lane);
public sealed record ReorderDevicesRequest(List<Guid> DeviceIds);
public sealed record ReorderDeviceParticipantsRequest(List<Guid> ParticipantIds);
public sealed record CreateScopeRequest(string Scope, List<Guid> GroupByCategoryIds, bool IncludeAverage, bool IncludeGroupScores, bool IncludeEqualizers, bool IncludePersonalBest, List<Guid> DisplayCategoryIds);
public sealed record LiveScoringMatch(Guid Id, DateOnly Date, string Name);
public sealed record LiveScoringEntry(int Position, bool NeedsTieBreaker, string Line1, string? Line2, double? Average, int Arrows, int Score, bool AboveTarget = false);
public sealed record LiveScoringBlock(string Name, IReadOnlyList<LiveScoringEntry> Entries);
public sealed record LiveScoringPage(int Timeout, string? Logo, string Tenant, string MatchName, DateOnly MatchDate, int Ends, int ArrowsPerEnd, int? GroupEnds, IReadOnlyList<LiveScoringBlock> Blocks);
public sealed record ScorekeeperCategoryValue(int Id, string Name);
public sealed record ScorekeeperCategory(Guid Id, string Name, IReadOnlyList<ScorekeeperCategoryValue> Values);
public sealed record ScorekeeperKey(string Id, string Label, int Value, string Color);
public sealed record ScorekeeperParticipantCategory(Guid Id, string Name, string? Value);
public sealed record ScorekeeperMatchParticipant(string? FederationNumber, string Name, string? Info, IReadOnlyList<ScorekeeperParticipantCategory> Categories, Guid MatchParticipantId, Guid? TenantParticipantId, IReadOnlyList<string>? AvailableKeyIDs, IReadOnlyList<string?> ArrowScores, bool Signed, DateTimeOffset? SignedAtUtc, string? ArcherSignatureDataUrl, string? MarkerSignatureDataUrl);
public sealed record ScorekeeperMatch(string Device, string Match, int Ends, int ArrowsPerEnd, int? GroupEnds, IReadOnlyList<ScorekeeperCategory> Categories, bool AllowModifyParticipants, bool AllowCustomParticipants, IReadOnlyList<ScorekeeperKey> Keyboard, IReadOnlyList<ScorekeeperMatchParticipant> Participants, string SignatureMode);
public sealed record ScorekeeperParticipantInfo(Guid? MatchParticipantId, Guid? TenantParticipantId, string? FederationNumber, string Name, string? Info, IReadOnlyList<ScorekeeperParticipantCategory> Categories);
public sealed record ScorekeeperParticipantOptions(IReadOnlyList<ScorekeeperParticipantInfo> Unassigned, IReadOnlyList<ScorekeeperParticipantInfo> Assigned, IReadOnlyList<ScorekeeperParticipantInfo> Potential);
public sealed record ScorekeeperParticipantRequest(Guid? MatchParticipantId, Guid? TenantParticipantId, string? FederationNumber, string? Name, string? Info, IReadOnlyList<ScorekeeperParticipantCategory>? Categories, IReadOnlyList<string>? AvailableKeyIDs, IReadOnlyList<string?>? ArrowScores);
public sealed record ScorekeeperScoreUpdate(int Index, string? Old, string? New);
public sealed record ScorekeeperScoreUpdates(Guid MatchParticipantId, IReadOnlyList<ScorekeeperScoreUpdate> Updates);
public sealed record ScorekeeperScoreConflict(int Index, string? Current, string? Old, string? New);
public sealed record ScorekeeperScoreUpdateResult(Guid MatchParticipantId, string Error, IReadOnlyList<ScorekeeperScoreConflict> Conflicts);
public sealed record ScorekeeperTime(DateTimeOffset Time);
public sealed record CreateCompetitionRequest(string Name, DateOnly StartDate, DateOnly EndDate, List<Guid> GroupByCategoryIds);
public sealed record CreateRoundRequest(int Order, string ShortName, string LongName);
public sealed record UpdateRoundRequest(string ShortName, string LongName);
public sealed record ReorderRoundsRequest(List<Guid> RoundIds);
public sealed record AssignMatchRequest(Guid MatchId);
public sealed record CreateCompetitionRuleRequest(string Name, List<Guid> RoundIds, int HighestScores, int MinimumScores, string Aggregation);
public sealed record UpdateCompetitionRuleRequest(string Name, List<Guid> RoundIds, int HighestScores, int MinimumScores, string Aggregation);
public sealed record ReorderCompetitionRulesRequest(List<Guid> RuleIds);
public sealed record CompetitionResultScore(int Value, bool Used);
// One scoring rule's contribution to an entry: every round the rule covers (in round order), with the value the rule
// actually aggregates for that round (raw score, or f1 points for an f1 rule; null when no score) and whether it counted.
public sealed record CompetitionResultRuleRound(Guid RoundId, int? Value, bool Used);
public sealed record CompetitionResultRule(string Name, string Aggregation, int Total, IReadOnlyList<CompetitionResultRuleRound> Rounds);
// Average is per arrow over the rounds that count for at least one rule (null when none do).
public sealed record CompetitionResultEntry(string? Position, bool NeedsTieBreaker, string Name, bool Disqualified, int? Total, IReadOnlyDictionary<Guid, CompetitionResultScore> RoundScores, IReadOnlyDictionary<string, int> RuleScores, IReadOnlyList<CompetitionResultRule> Rules, Guid? ParticipantId = null, string? FederationNumber = null, double? Average = null);
public sealed record CompetitionResultGroup(string Name, IReadOnlyList<CompetitionResultEntry> Entries);
public sealed record CompetitionResultRound(Guid Id, string ShortName, string LongName, int Order);
// Results publication (anonymous /results/{slug} pages)
public sealed record UpdatePublicationRequest(bool Published, string? Slug, bool IncludeActiveMatches = true);
public sealed record PublicationResponse(string? PublishedSlug, bool IncludeActiveMatches);
public sealed record PublishedMatchEntry(int Position, bool NeedsTieBreaker, string Name, string? FederationNumber, double Average, int Arrows, int Score);
public sealed record PublishedMatchBlock(string Name, IReadOnlyList<PublishedMatchEntry> Entries);
// One distinct narrowcast-profile grouping: the names of the categories grouped on, and one block per value combination.
public sealed record PublishedMatchGrouping(IReadOnlyList<string> CategoryNames, IReadOnlyList<PublishedMatchBlock> Blocks);
public sealed record PublishedMatchResults(int Ends, int ArrowsPerEnd, IReadOnlyList<PublishedMatchEntry> Ungrouped, IReadOnlyList<PublishedMatchGrouping> Groupings);
public sealed record PublishedCompetitionRound(Guid Id, string ShortName, string LongName);
// Score null = did not shoot that round. Counts = the score is part of the competition total. F1Points only for rounds an f1 rule covers.
public sealed record PublishedCompetitionRoundScore(Guid RoundId, int? Score, int? F1Points, bool Counts);
// Total is the competition total (what ranks); MatchScoreTotal the sum of the counting match scores; F1Points the f1 points gathered (null without f1 rules).
// CountingRoundIdsByRule lines up with PublishedCompetitionResults.Rules: the rounds each rule actually used for this archer.
public sealed record PublishedCompetitionEntry(string Position, string? FederationNumber, string Name, double? Average, int Total, int MatchScoreTotal, int? F1Points, IReadOnlyList<PublishedCompetitionRoundScore> Rounds, IReadOnlyList<IReadOnlyList<Guid>> CountingRoundIdsByRule);
// One scoring rule, with the rounds it covers in round order; the page shows one line of scores per rule.
public sealed record PublishedCompetitionRule(string Name, bool UsesF1, IReadOnlyList<Guid> RoundIds);
public sealed record PublishedCompetitionGroup(string Name, IReadOnlyList<PublishedCompetitionEntry> Entries);
public sealed record PublishedCompetitionResults(bool UsesF1, bool IsGrouped, IReadOnlyList<PublishedCompetitionRound> Rounds, IReadOnlyList<PublishedCompetitionGroup> Groups, IReadOnlyList<PublishedCompetitionEntry> Ungrouped, IReadOnlyList<PublishedCompetitionRule> Rules);
// Kind is "match" or "competition"; at most one of Match/Competition is set (neither for a match that is still active while
// active matches are excluded). EndDate equals StartDate for a match. ActiveMatchCount: open matches behind these results -
// included (provisional) when IncludesActiveMatches, otherwise left out.
public sealed record PublishedResults(string Kind, string Tenant, string? Logo, string Name, DateOnly StartDate, DateOnly EndDate, bool IncludesActiveMatches, int ActiveMatchCount, PublishedMatchResults? Match, PublishedCompetitionResults? Competition);
public sealed record CompetitionResultsDocument(string CompetitionName, DateOnly StartDate, DateOnly EndDate, IReadOnlyList<CompetitionResultRound> Rounds, IReadOnlyList<CompetitionResultGroup> Groups);

// Backup and restore
public sealed record CreateBackupRequest(bool IncludeSubTenants);
public sealed record RestoreBackupResult(Guid NewTenantId, string NewTenantName, IReadOnlyList<string> Warnings);

// Personal Best tracking
public sealed record PersonalBestStatus(bool Enabled, bool OwnedHere, Guid? OwningTenantId);
public sealed record SavePersonalBestClassifiersRequest(List<string> Classifiers);
public sealed record PersonalBestDisciplineValueRef(Guid TenantId, Guid CategoryId, int ValueId);
public sealed record SavePersonalBestDisciplineRequest(Guid? Id, string Name, List<PersonalBestDisciplineValueRef> Values);
public sealed record SavePersonalBestDisciplinesRequest(List<SavePersonalBestDisciplineRequest> Disciplines);
public sealed record PersonalBestDisciplineValueView(Guid TenantId, string TenantName, Guid CategoryId, string CategoryName, int ValueId, string ValueName);
public sealed record PersonalBestDisciplineView(Guid Id, string Name, IReadOnlyList<PersonalBestDisciplineValueView> Values);
public sealed record PersonalBestAvailableValue(Guid TenantId, string TenantName, Guid CategoryId, string CategoryName, int ValueId, string ValueName, Guid? TakenByDisciplineId);
public sealed record SavePersonalBestExportColumnRequest(string ColumnName, string Field, string? DateFormat);
public sealed record SavePersonalBestExportConfigRequest(string ExportMode, string TableName, List<SavePersonalBestExportColumnRequest> Columns);
public sealed record PersonalBestExportColumnView(string ColumnName, string Field, string? DateFormat);
public sealed record PersonalBestExportConfigView(string ExportMode, string TableName, IReadOnlyList<PersonalBestExportColumnView> Columns);
public sealed record SavePersonalBestImportConfigRequest(string TableName, string DateColumn, string FederationNumberColumn, string NameColumn, string DisciplineColumn, string MatchClassifierColumn, string ScoreColumn, string UpdateDateColumn);
public sealed record PersonalBestImportConflictView(string FederationNumber, string Discipline, string MatchClassifier, string ConflictType, bool Actionable);
public sealed record PersonalBestImportResult(int NewArchers, int NewRegistrations, IReadOnlyList<string> Warnings, Guid? BatchId, IReadOnlyList<PersonalBestImportConflictView> Conflicts);
public sealed record PersonalBestConflictResolution(string FederationNumber, string Discipline, string MatchClassifier, string Action);
public sealed record ResolvePersonalBestConflictsRequest(List<PersonalBestConflictResolution> Resolutions);
// Participant list member federation numbers (temporary CS numbers, personal-best entries under a member's current number)
public sealed record GeneratedFederationNumber(string FederationNumber);
public sealed record PersonalBestEntryPreview(DateOnly Date, int Score, string Discipline, string MatchClassifier);
public sealed record MemberPersonalBestEntries(string? FederationNumber, int TotalCount, IReadOnlyList<PersonalBestEntryPreview> Recent);
public sealed record PersonalBestLogRow(string FederationNumber, string Name, string Discipline, string MatchClassifier, DateOnly Date, int Score);
// System health (GET api/health). Detail and DurationMs are null unless details are included; Version is null for anonymous callers.
public sealed record SystemHealthCheckEntry(string Name, string Status, string? Detail, long? DurationMs);
public sealed record SystemHealthReport(string Status, string? Version, DateTimeOffset CheckedAtUtc, bool DetailsIncluded, IReadOnlyList<SystemHealthCheckEntry> Checks);
