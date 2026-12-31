using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Application.Visits;

public sealed record QuotedLineView(string Description, int Quantity, decimal Amount, EyeSide Eye, CoverageReason Finding, decimal Allowed, decimal InsurerPays);

/// <summary>PatientPaysIfAgreed is there only if a service still needs the insurer's yes.</summary>
public sealed record QuotedOptionView(int Number, decimal Total, decimal PatientPays, decimal InsurerPays, decimal? PatientPaysIfAgreed, IReadOnlyList<QuotedLineView> Lines);

/// <summary>The choice that costs the patient less stands first.</summary>
public sealed record QuotationView(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset ValidUntil, bool IsCurrent, int? ChosenOption, DateTimeOffset? ChosenAt, bool IsOutdated,
    IReadOnlyList<QuotedOptionView> Options);

/// <summary>Estimates for the patient of an open visit. Null means "not found", also for another clinic's visit.</summary>
public interface IQuotationService
{
    Task<IReadOnlyList<QuotationView>?> ListAsync(Actor actor, Guid visitId, CancellationToken cancellationToken);

    /// <summary>Asks about cover again first. That question is recorded, counts towards the hourly limit, and the patient sees it.</summary>
    Task<(EligibilityStatus Status, Guid? Id)?> MakeAsync(Actor actor, Guid visitId, int version, IReadOnlyList<NewVisitLine>? other, CancellationToken cancellationToken);

    /// <summary>Writes down the patient's choice. The other choice then becomes the services of the visit.</summary>
    Task<bool> ChooseAsync(Actor actor, Guid visitId, Guid quotationId, int choice, CancellationToken cancellationToken);
}

public sealed record ReadinessItem(ReadinessKind Kind, bool Stops, IReadOnlyList<string> Codes, DateOnly? Until);

public interface IReadinessService
{
    /// <summary>What to look at before sending. Null means "not found". Only while the services can still change.</summary>
    Task<IReadOnlyList<ReadinessItem>?> LookAsync(Actor actor, Guid claimId, CancellationToken cancellationToken);
}
