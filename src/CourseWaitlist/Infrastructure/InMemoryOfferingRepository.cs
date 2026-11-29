using CourseWaitlist.Application;
using CourseWaitlist.Domain;

namespace CourseWaitlist.Infrastructure;

/// <summary>Holds one offering aggregate in memory. Access is serialised by the application service.</summary>
public sealed class InMemoryOfferingRepository : IOfferingRepository
{
    private CourseOffering _offering;

    public InMemoryOfferingRepository(CourseOffering offering)
    {
        ArgumentNullException.ThrowIfNull(offering);
        _offering = offering;
    }

    public CourseOffering GetOffering() => _offering;

    public void Save(CourseOffering offering)
    {
        ArgumentNullException.ThrowIfNull(offering);
        _offering = offering;
    }
}
