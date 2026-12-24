using Microsoft.Extensions.Options;
using MSM.BL.Concrete;
using MSM.BL.Options;
using MSM.BL.Validators;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.DAL.Concrete.InMemory;
using Xunit;

namespace MSM.Tests;

public class ProjectDiagramServiceTests
{
    private const string Owner = "owner@company.com";
    private const string Source = "sequenceDiagram\n  Web->>API: Pay";

    [Fact]
    public async Task Save_ReplacesTheSameTitle_AndOnlyMembersMayReadWriteOrDelete()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
        var (developers, projects, publisher) = (new InMemoryDeveloperRepository(), new InMemoryProjectRepository(), new NullTeamNotificationPublisher());
        var options = Options.Create(new MsmOptions());
        var ownerId = (await developers.UpsertAsync(Owner, "Owner", null, time.GetUtcNow().UtcDateTime)).Id;
        var projectService = new ProjectService(projects, developers, publisher, new InMemoryActiveWorkStore(options, time), options, time);
        async Task<Guid> CreateAsync(string name)
            => (await projectService.CreateProjectAsync(ownerId, Owner, "Owner", new CreateProjectRequestDto(name, name, null))).Value!.Id;
        var (shop, blog) = (await CreateAsync("shop"), await CreateAsync("blog"));
        var service = new ProjectDiagramService(new InMemoryProjectDiagramRepository(), projects, publisher, time);

        var first = (await service.SaveAsync(shop, ownerId, Owner, false, new SaveDiagramRequestDto("Checkout", DiagramKind.Flow, "flowchart LR"))).Value!;
        await service.SaveAsync(shop, ownerId, Owner, false, new SaveDiagramRequestDto(" checkout ", DiagramKind.Sequence, Source));
        var diagram = Assert.Single((await service.GetAsync(shop, ownerId, Owner, false)).Value!);
        Assert.Equal((first.Id, DiagramKind.Sequence, Source), (diagram.Id, diagram.Kind, diagram.Source));

        const string outsider = "outsider@company.com";
        var outsiderId = Guid.NewGuid();
        Assert.Equal(403, (await service.GetAsync(shop, outsiderId, outsider, false)).Error!.StatusCode);
        Assert.Equal(403, (await service.SaveAsync(shop, outsiderId, outsider, false, new SaveDiagramRequestDto("X", DiagramKind.Sequence, Source))).Error!.StatusCode);
        Assert.Equal(403, (await service.DeleteAsync(shop, first.Id, outsiderId, outsider, false)).Error!.StatusCode);
        Assert.Equal(404, (await service.DeleteAsync(blog, first.Id, ownerId, Owner, false)).Error!.StatusCode);
        Assert.True((await service.DeleteAsync(shop, first.Id, ownerId, Owner, false)).IsSuccess);
    }

    [Theory]
    [InlineData(DiagramKind.Sequence, Source, true)]
    [InlineData(DiagramKind.UseCase, "usecase-beta\nactor Customer", true)]
    [InlineData(DiagramKind.Flow, Source, false)]
    [InlineData(DiagramKind.Flow, "flowcharts", false)]
    [InlineData((DiagramKind)9, Source, false)]
    [InlineData(DiagramKind.Flow, "flowchart LR\n  A@{ img: \"https://tracker.test/a.png\" }", false)]
    [InlineData(DiagramKind.Flow, "flowchart LR\n  A@{ \"img\": \"http:/tracker.test/a.png\" }", false)]
    [InlineData(DiagramKind.Flow, "flowchart LR\n  A[<IMG src=x>]", false)]
    [InlineData(DiagramKind.Flow, "flowchart LR\n%%{init: {}}%%", false)]
    [InlineData(DiagramKind.Flow, null, false)]
    public void Validator_AcceptsOnlyTheRightKeyword_AndNothingThatLoadsFromTheWeb(DiagramKind kind, string? source, bool valid)
        => Assert.Equal(valid, new SaveDiagramRequestValidator().Validate(new SaveDiagramRequestDto("Pay", kind, source!)).IsValid);
}
