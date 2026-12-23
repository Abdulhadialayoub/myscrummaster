using MSM.DAL.Entities;

namespace MSM.BL.Helpers;

public static class ProjectMembershipHelper
{
    /// <summary>The one rule for "has access to this project": an Active member with this id or email.</summary>
    public static ProjectMemberEntity? FindActiveMember(
        this IEnumerable<ProjectMemberEntity> members,
        Guid developerId,
        string email)
    {
        var trimmedEmail = email.Trim();
        return members.FirstOrDefault(m =>
            string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase)
            && (m.DeveloperId == developerId
                || string.Equals(m.Email, trimmedEmail, StringComparison.OrdinalIgnoreCase)));
    }
}
