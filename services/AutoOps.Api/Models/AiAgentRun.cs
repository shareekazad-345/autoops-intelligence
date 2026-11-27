
using System;
using System.Collections.Generic;

namespace AutoOps.Api.Models;

// ========================================
// 1. FOUR SPECIALIZED AI AGENTS
// ========================================

public enum AiAgentType
{
    DamageVision,
    DamageTriage,
    RepairEstimator,
    WorkshopCoordinator
}

// ========================================
// 2. AGENT EXECUTION STATUS
// ========================================

public enum AiRunStatus
{
    Queued,
    Running,
    Completed,
    NeedsMoreEvidence,
    Failed
}

// ========================================
// 3. AI AGENT EXECUTION RECORD
// ========================================

public class AiAgentRun
{
    // Unique execution identifier
    public Guid Id { get; set; } = Guid.NewGuid();

    // Inspection being processed
    public Guid InspectionReportId { get; set; }

    public InspectionReport InspectionReport { get; set; }
        = null!;

    // Staff member who requested the analysis
    public Guid RequestedByUserId { get; set; }

    public ApplicationUser RequestedByUser { get; set; }
        = null!;

    // Which specialized agent is responsible?
    public AiAgentType AgentType { get; set; }

    // New execution starts in the queue.
    public AiRunStatus Status { get; set; }
        = AiRunStatus.Queued;

    // AI provider and model identifiers
    public string? Provider { get; set; }

    public string? ModelName { get; set; }

    // Supports tracking changes to prompts.
    public string PromptVersion { get; set; } = "v1";

    // Structured agent result, stored as JSON.
    // We will define and validate its schema
    // when implementing each actual AI agent.
    public string? ResultJson { get; set; }

    // Safe failure summary for troubleshooting.
    public string? ErrorSummary { get; set; }

    // Audit timestamps
    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    // Photographs associated with this execution
    public ICollection<AiAgentRunEvidence> EvidenceImages
        { get; set; } = new List<AiAgentRunEvidence>();
}
