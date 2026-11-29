using CourseWaitlist.Domain;

namespace CourseWaitlist.Application;

/// <summary>Port for the single course offering handled by this slice (Repository pattern).</summary>
public interface IOfferingRepository
{
    CourseOffering GetOffering();

    void Save(CourseOffering offering);
}
