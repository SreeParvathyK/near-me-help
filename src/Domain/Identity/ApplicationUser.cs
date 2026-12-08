// <copyright file="ApplicationUser.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Providers;
using Microsoft.AspNetCore.Identity;

namespace LocalService.Domain.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public ProviderProfile? ProviderProfile { get; set; }
}
