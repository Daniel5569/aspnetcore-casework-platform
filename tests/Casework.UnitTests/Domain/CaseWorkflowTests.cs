using Casework.Domain.Cases;
using Casework.Domain.Common;
using FluentAssertions;

namespace Casework.UnitTests.Domain;

public sealed class CaseWorkflowTests
{
    [Theory]
    [InlineData(CaseStatus.Draft, CaseAction.Submit, CaseStatus.Submitted)]
    [InlineData(CaseStatus.Submitted, CaseAction.BeginReview, CaseStatus.UnderReview)]
    [InlineData(CaseStatus.UnderReview, CaseAction.RequestInfo, CaseStatus.InfoRequested)]
    [InlineData(CaseStatus.InfoRequested, CaseAction.ProvideInfo, CaseStatus.UnderReview)]
    [InlineData(CaseStatus.UnderReview, CaseAction.Approve, CaseStatus.Approved)]
    [InlineData(CaseStatus.UnderReview, CaseAction.Reject, CaseStatus.Rejected)]
    [InlineData(CaseStatus.Approved, CaseAction.Archive, CaseStatus.Archived)]
    [InlineData(CaseStatus.Rejected, CaseAction.Archive, CaseStatus.Archived)]
    public void Next_returns_expected_status_for_legal_transitions(CaseStatus from, CaseAction action, CaseStatus expected)
    {
        CaseWorkflow.Next(from, action).Should().Be(expected);
    }

    [Theory]
    [InlineData(CaseStatus.Draft, CaseAction.Approve)]
    [InlineData(CaseStatus.Draft, CaseAction.Archive)]
    [InlineData(CaseStatus.Submitted, CaseAction.Approve)]
    [InlineData(CaseStatus.Approved, CaseAction.Reject)]
    [InlineData(CaseStatus.Archived, CaseAction.Submit)]
    [InlineData(CaseStatus.UnderReview, CaseAction.Submit)]
    public void Next_throws_for_illegal_transitions(CaseStatus from, CaseAction action)
    {
        var act = () => CaseWorkflow.Next(from, action);
        act.Should().Throw<IllegalCaseTransitionException>()
            .Which.From.Should().Be(from);
    }

    [Fact]
    public void AllowedActions_from_UnderReview_offers_the_three_review_outcomes()
    {
        CaseWorkflow.AllowedActions(CaseStatus.UnderReview)
            .Should().BeEquivalentTo([CaseAction.RequestInfo, CaseAction.Approve, CaseAction.Reject]);
    }

    [Fact]
    public void AllowedActions_from_Archived_is_empty()
    {
        CaseWorkflow.AllowedActions(CaseStatus.Archived).Should().BeEmpty();
    }

    [Fact]
    public void Archived_is_terminal()
    {
        CaseWorkflow.IsTerminal(CaseStatus.Archived).Should().BeTrue();
        CaseWorkflow.IsTerminal(CaseStatus.Approved).Should().BeFalse();
    }
}
