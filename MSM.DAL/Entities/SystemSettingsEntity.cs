namespace MSM.DAL.Entities;

/// <summary>Settings a Super Admin changed in the dashboard. There is one row at most.</summary>
public class SystemSettingsEntity
{
    public int Id { get; set; } = 1;
    public int? ActivityRetentionHours { get; set; }
}
