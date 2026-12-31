using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Domain.Work;

public enum WorkKind
{
    Visit,
    Authorization,
    Claim,
    Outside,
}

/// <summary>The next thing to do. The order is the order of the list: the most urgent first.</summary>
public enum WorkNext
{
    /// <summary>The insurer asked, and its answer waits for us.</summary>
    AnswerInsurer,

    /// <summary>The insurer's time is over. Treat if the patient needs it, and note it.</summary>
    NoAnswerInTime,

    /// <summary>The insurer took an approval back before the day of care.</summary>
    ReadWithdrawal,

    /// <summary>An approval ends within three days and is not used yet.</summary>
    UseApprovalSoon,

    /// <summary>Partly approved: payment waits until the clinic accepts or appeals.</summary>
    AcceptOrAppeal,

    /// <summary>A colleague must check what somebody wrote down about an outside insurer.</summary>
    CheckOutside,

    /// <summary>A draft that was not sent.</summary>
    SendClaim,
    ReadRefusal,
    ContinueVisit,
    CloseVisit,
    UseApproval,
    WaitForInsurer,
    WaitForPayment,
    Nothing,
}

/// <summary>Shows who is on a piece of work. It never stops a colleague from helping, so nobody's absence blocks care.</summary>
public sealed class WorkTask
{
    /// <summary>An approval that ends this soon moves up in the list.</summary>
    public const int SoonDays = 3;

    private WorkTask() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public WorkKind Kind { get; private set; }
    public Guid SubjectId { get; private set; }
    public Guid TakenBy { get; private set; }
    public DateTimeOffset TakenAt { get; private set; }

    public static WorkTask Take(Guid providerId, WorkKind kind, Guid subjectId, Guid takenBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        ProviderId = providerId,
        Kind = kind,
        SubjectId = subjectId,
        TakenBy = takenBy,
        TakenAt = now,
    };

    public void PassTo(Guid colleague, DateTimeOffset now) => (TakenBy, TakenAt) = (colleague, now);

    /// <summary>Who may open such work, and so take it.</summary>
    public static ClinicDuties DutiesFor(WorkKind kind) => kind switch
    {
        WorkKind.Visit => ClinicDuties.FrontDesk | ClinicDuties.InsuranceDesk,
        WorkKind.Claim => ClinicDuties.InsuranceDesk | ClinicDuties.Billing,
        _ => ClinicDuties.InsuranceDesk,
    };

    /// <summary>Who can do the next thing. Somebody at the front desk may see that a claim waits, but not send it.</summary>
    public static ClinicDuties DutiesFor(WorkKind kind, WorkNext next) => next switch
    {
        WorkNext.WaitForInsurer or WorkNext.WaitForPayment or WorkNext.Nothing => ClinicDuties.None,
        WorkNext.AcceptOrAppeal => ClinicDuties.InsuranceDesk | ClinicDuties.Billing,
        WorkNext.ContinueVisit or WorkNext.CloseVisit => DutiesFor(kind),
        _ => ClinicDuties.InsuranceDesk,
    };
}
