using App.Application.Features.Meetings;
using App.Testing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Auth
{
    /// <summary>
    /// What somebody who has not signed in may send (BackEnd/CLAUDE.md "Sign-in"; release note): an open endpoint that takes a
    /// body limits it to 16 KB, only the code host's hook takes more (25 MB, GitHub's own limit); a meeting pass opens the
    /// media server's client calls and nothing else of it.
    /// </summary>
    public sealed class OpenEndpointTests
    {
        private const string Hook = "api/CodeHost/Hook";

        [Theory, ClassData(typeof(Engines))]
        public async Task An_open_endpoint_that_takes_a_body_limits_its_size(string engine)
        {
            var host = await Hosts.For(engine);
            var open = host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
                .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null
                    && e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Any(m => m is "POST" or "PUT" or "PATCH") == true)
                .Select(e => (Path: e.RoutePattern.RawText!.TrimStart('/'), Most: e.Metadata.GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize))
                .ToList();
            Assert.Contains(open, e => e.Path.Equals("api/Auth/SignIn", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(open, e => e.Path.Equals(Hook, StringComparison.OrdinalIgnoreCase));
            Assert.All(open, e => Assert.True(
                e.Most <= (e.Path.Equals(Hook, StringComparison.OrdinalIgnoreCase) ? 25 * 1024 * 1024 : 16 * 1024),
                $"{e.Path} reads {(e.Most is null ? "any size" : e.Most + " bytes")} from somebody who has not signed in"));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_media_servers_other_addresses_cannot_be_reached_through_the_meetings(string engine)
        {
            var host = await Hosts.For(engine);
            async Task<HttpStatusCode> Ask(string rest) =>
                (await host.Anonymous().Get<JsonElement>($"{MeetingService.MediaPath.TrimStart('/')}/{rest}")).Status;
            Assert.Equal(HttpStatusCode.Unauthorized, await Ask("rtc/validate")); // a client's call: only its pass is missing
            Assert.Equal(HttpStatusCode.NotFound, await Ask("twirp/livekit.RoomService/ListRooms"));
            Assert.Equal(HttpStatusCode.NotFound, await Ask("rtc/%252e%252e/twirp/livekit.RoomService/ListRooms"));
            Assert.Equal(HttpStatusCode.NotFound, await Ask("rtc%5C..%5Ctwirp%5Clivekit.RoomService%5CListRooms"));
        }
    }
}
