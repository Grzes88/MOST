using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Infrastructure.DAL;

namespace Most.IntegrationTests.Auth;

[Collection(ApiCollection.Name)]
public sealed class RefreshTokenConcurrencyTests(MostApiFactory factory)
{
    [Fact]
    public async Task RotatingSameTokenTwice_SecondSaveFailsOnRowVersion()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = await factory.CreateUserAsync();
        var token = RefreshToken.Create(user.Id, new string('a', RefreshToken.TokenHashLength), DateTimeOffset.UtcNow, TimeSpan.FromDays(1));

        await using (var setup = factory.Services.CreateAsyncScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<MostDbContext>();
            db.RefreshTokens.Add(token);
            await db.SaveChangesAsync(ct);
        }

        await using var firstScope = factory.Services.CreateAsyncScope();
        await using var secondScope = factory.Services.CreateAsyncScope();
        var first = firstScope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var second = secondScope.ServiceProvider.GetRequiredService<IAppDbContext>();

        // Both requests read the token before either of them saves.
        var firstCopy = await first.RefreshTokens.SingleAsync(t => t.Id == token.Id, ct);
        var secondCopy = await second.RefreshTokens.SingleAsync(t => t.Id == token.Id, ct);

        firstCopy.Revoke(DateTimeOffset.UtcNow, new string('b', RefreshToken.TokenHashLength));
        await first.SaveChangesAsync(ct);

        secondCopy.Revoke(DateTimeOffset.UtcNow, new string('c', RefreshToken.TokenHashLength));
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(ct));
    }
}
