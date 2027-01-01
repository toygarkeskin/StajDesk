using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using StajDesk.Api.Common;
using StajDesk.Api.Features;

namespace StajDesk.Tests;

/// <summary>
/// Yetkilendirme "varsayılan kapalı" kalmalı: <see cref="ApiController"/> sınıf düzeyinde <c>[Authorize]</c> taşır; yeni bir uç yetkisiz kalmasın diye
/// (1) her controller bu tabandan türemeli, (2) anonim uçların kümesi sabit ve bilinçli bir liste olmalı.
/// Yeni bir anonim uç eklemek bu listeyi değiştirmeyi gerektirir; böylece gözden geçirmede görünür olur.
/// Kapsam dışı: <c>Program.cs</c> içindeki minimal API uçları (ör. <c>/api/health</c>) yansımayla bulunamaz.
/// </summary>
public class AuthorizationCoverageTests
{
    private static readonly Assembly Api = typeof(ApiController).Assembly;

    private static IEnumerable<Type> Controllers =>
        Api.GetTypes().Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t));

    private static IEnumerable<(Type Controller, MethodInfo Action)> Actions =>
        Controllers.SelectMany(c => c
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any())
            .Select(m => (c, m)));

    /// <summary>Kimlik doğrulama olmadan çağrılabilen eylemler: giriş akışı ve herkese açık site içeriği.</summary>
    private static readonly string[] ExpectedAnonymous =
    [
        "AuthController.Login", "AuthController.VerifyCode", "AuthController.ResendCode", "AuthController.PasskeyOptions",
        "AuthController.PasskeyLogin", "AuthController.Refresh", "AuthController.Logout",
        // Kayıt: varsayılan kapalı, açıkken yalnız izinli alan adı ve Çalışan rolü (RegistrationService)
        "AuthController.RegistrationStatus", "AuthController.Register",
        // Demo: varsayılan kapalı; yalnızca Çalışan rolündeki demo hesabına salt okunur oturum açar (DemoReadOnlyMiddleware)
        "AuthController.Demo",
        "PublicController.Home", "PublicController.Market", "PublicController.Weather", "PublicController.Theme",
    ];

    [Fact]
    public void Taban_sinif_Authorize_tasir()
    {
        Assert.NotNull(typeof(ApiController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.Null(typeof(ApiController).GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public void Her_controller_ApiController_tabanindan_turer()
    {
        Assert.NotEmpty(Controllers);
        var disarida = Controllers.Where(c => !typeof(ApiController).IsAssignableFrom(c)).Select(c => c.Name).ToList();
        Assert.True(disarida.Count == 0, "ApiController'dan türemeyen controller (varsayılan [Authorize]'ı kaçırır): " + string.Join(", ", disarida));
    }

    [Fact]
    public void Anonim_uclar_beklenen_listeyle_ayni()
    {
        var anonim = Actions
            .Where(x => x.Action.GetCustomAttribute<AllowAnonymousAttribute>() is not null || x.Controller.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            .Select(x => $"{x.Controller.Name}.{x.Action.Name}")
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.True(anonim.SequenceEqual(ExpectedAnonymous.Order(StringComparer.Ordinal)),
            "Anonim uç kümesi değişti. Bilinçli ise ExpectedAnonymous'u güncelleyin. Gerçek: " + string.Join(", ", anonim));
    }
}
