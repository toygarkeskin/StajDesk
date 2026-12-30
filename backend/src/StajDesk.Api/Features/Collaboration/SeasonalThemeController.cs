using Microsoft.AspNetCore.Mvc;
using StajDesk.Api.Common;
using StajDesk.Domain;

namespace StajDesk.Api.Features;

[Route("api/seasonal-theme")]
[HasPermission(Permissions.ContentManage)]
public class SeasonalThemeController(SeasonalThemeService svc) : ApiController
{
    [HttpGet] public async Task<IActionResult> Get(CancellationToken ct) => Ok(await svc.GetAsync(ct));
    [HttpPut] public async Task<IActionResult> Save(SaveSeasonalThemeRequest req, CancellationToken ct) => Ok(await svc.SaveAsync(req, ct), "Yılbaşı görünümü güncellendi.");
}
