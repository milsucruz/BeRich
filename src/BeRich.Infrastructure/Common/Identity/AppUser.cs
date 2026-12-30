using Microsoft.AspNetCore.Identity;

namespace BeRich.Infrastructure.Common.Identity;

/// <summary>The single user of an installation (B8). Created only by the <c>user create</c> command.</summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public AppUser()
    {
        Id = Guid.CreateVersion7();
        SecurityStamp = Guid.NewGuid().ToString();
    }
}
