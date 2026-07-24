using Casework.Domain.Cases;
using Casework.Domain.Common;
using FluentAssertions;

namespace Casework.UnitTests.Domain;

public sealed class CaseFileTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 24, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly Guid Citizen = Guid.NewGuid();

    private static CaseType TypeWithSla(int slaDays) =>
        new(Tenant, "RES", "Certificato di residenza", slaDays, requiresAttachment: false);

    private static CaseFile NewDraft(int slaDays = 15) =>
        CaseFile.Draft(Tenant, "RM-2026-0001", TypeWithSla(slaDays), Citizen, "Residence certificate");

    [Fact]
    public void Draft_starts_in_Draft_with_no_history()
    {
        var caseFile = NewDraft();
        caseFile.Status.Should().Be(CaseStatus.Draft);
        caseFile.Transitions.Should().BeEmpty();
        caseFile.SlaDays.Should().Be(15);
    }

    [Fact]
    public void Submit_sets_submitted_and_due_dates_from_sla()
    {
        var caseFile = NewDraft(slaDays: 30);
        caseFile.Apply(CaseAction.Submit, "clerk-1", Now);

        caseFile.Status.Should().Be(CaseStatus.Submitted);
        caseFile.SubmittedAt.Should().Be(Now);
        caseFile.DueAt.Should().Be(Now.AddDays(30));
    }

    [Fact]
    public void Apply_appends_a_transition_row()
    {
        var caseFile = NewDraft();
        var transition = caseFile.Apply(CaseAction.Submit, "clerk-1", Now, "sent by citizen");

        caseFile.Transitions.Should().ContainSingle();
        transition.FromStatus.Should().Be(CaseStatus.Draft);
        transition.ToStatus.Should().Be(CaseStatus.Submitted);
        transition.Note.Should().Be("sent by citizen");
    }

    [Fact]
    public void Full_lifecycle_reaches_Archived()
    {
        var caseFile = NewDraft();
        caseFile.Apply(CaseAction.Submit, "clerk-1", Now);
        caseFile.Apply(CaseAction.BeginReview, "clerk-1", Now.AddDays(1));
        caseFile.Apply(CaseAction.Approve, "supervisor-1", Now.AddDays(2));
        caseFile.Apply(CaseAction.Archive, "clerk-1", Now.AddDays(3));

        caseFile.Status.Should().Be(CaseStatus.Archived);
        caseFile.DecidedAt.Should().Be(Now.AddDays(2));
        caseFile.Transitions.Should().HaveCount(4);
    }

    [Fact]
    public void BeginReview_assigns_and_records_the_instructing_officer()
    {
        var caseFile = NewDraft();
        caseFile.Apply(CaseAction.Submit, "clerk-1", Now);
        caseFile.Apply(CaseAction.BeginReview, "clerk-9", Now.AddDays(1));

        caseFile.AssignedToSubjectId.Should().Be("clerk-9");
        caseFile.InstructedBySubjectId.Should().Be("clerk-9");
    }

    [Fact]
    public void Illegal_transition_throws_and_leaves_state_untouched()
    {
        var caseFile = NewDraft();
        var act = () => caseFile.Apply(CaseAction.Approve, "clerk-1", Now);

        act.Should().Throw<IllegalCaseTransitionException>();
        caseFile.Status.Should().Be(CaseStatus.Draft);
        caseFile.Transitions.Should().BeEmpty();
    }

    [Fact]
    public void IsOverdue_is_true_only_when_past_due_and_undecided()
    {
        var caseFile = NewDraft(slaDays: 10);
        caseFile.Apply(CaseAction.Submit, "clerk-1", Now);

        caseFile.IsOverdue(Now.AddDays(5)).Should().BeFalse();
        caseFile.IsOverdue(Now.AddDays(11)).Should().BeTrue();

        caseFile.Apply(CaseAction.BeginReview, "clerk-1", Now.AddDays(11));
        caseFile.Apply(CaseAction.Approve, "supervisor-1", Now.AddDays(12));
        caseFile.IsOverdue(Now.AddDays(20)).Should().BeFalse(); // decided → not overdue
    }
}
