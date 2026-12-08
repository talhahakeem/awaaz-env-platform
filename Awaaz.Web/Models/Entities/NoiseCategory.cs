namespace Awaaz.Web.Models.Entities;

public class NoiseCategory
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public ICollection<NoiseReport> NoiseReports { get; set; } = [];
}
