using ZubeClaim.Infrastructure.Intelligence;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Authorizations;

/// <summary>Ends holds whose time is over. The limits look at the date themselves, so nothing waits for this.</summary>
public sealed class HoldCleaner(WorkerDatabase database) : HourlyCleaner(database, "SELECT app.release_lapsed_holds()");
