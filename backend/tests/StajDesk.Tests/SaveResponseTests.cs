using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>Kayıt, liste sınırının ya da süzgecinin dışında kalsa da yanıt dönmelidir; yoksa veri yazılır ama kullanıcı hata görür ve yineler.</summary>
public class SaveResponseTests
{
    private static CollaborationService Service(TestWorld w) => new(w.Db, w.Events, new NullCache(), w.Clock);

    [Fact]
    public async Task New_task_beyond_the_first_page_is_returned()
    {
        var w = new TestWorld();
        w.Db.Tasks.AddRange(Enumerable.Range(0, 200).Select(i => new WorkTask { Title = $"Eski {i}", CreatedById = w.Employee.Id, DueDate = new DateOnly(2026, 1, 1) }));
        await w.Db.SaveChangesAsync();

        var saved = await Service(w).SaveTaskAsync(null, new SaveTaskRequest(null, "Yeni görev", null, null, WorkTaskStatus.Todo, TicketPriority.Low, new DateOnly(2027, 1, 1)), w.EmployeeCtx, default);

        Assert.Equal("Yeni görev", saved.Title);
    }

    [Fact]
    public async Task Backdated_announcement_beyond_the_latest_hundred_is_returned()
    {
        var w = new TestWorld();
        w.Db.Announcements.AddRange(Enumerable.Range(0, 100).Select(i => new Announcement { Title = $"Duyuru {i}", Summary = "ö", Body = "m", AuthorId = w.Manager.Id, PublishAt = TestWorld.Now }));
        await w.Db.SaveChangesAsync();

        var saved = await Service(w).SaveAnnouncementAsync(null,
            new SaveAnnouncementRequest("Eski tarihli", "özet", "metin", AnnouncementKind.News, false, false, TestWorld.Now.AddYears(-1), null, null, false), w.ManagerCtx, default);

        Assert.Equal("Eski tarihli", saved.Title);
    }

    [Fact]
    public async Task On_call_shift_that_ended_long_ago_is_returned()
    {
        var w = new TestWorld();

        var saved = await Service(w).AddOnCallAsync(new SaveOnCallRequest(w.Agent.Id, "BT", TestWorld.Now.AddDays(-30), TestWorld.Now.AddDays(-29), null), default);

        Assert.Equal("BT", saved.Team);
    }
}
