using System.CommandLine;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Hosting;

namespace Wolfgang.Barefoot.Admin;

/// <summary>
/// The verb <c>bf search</c> and its step <c>list</c> (ADR 0005, ADR 0007): lists every owner's
/// searches, or one owner's, reading every page of the API's list. An Admin sees every owner's; a
/// caller without the role sees only their own, as the API decides.
/// </summary>
internal static class SearchCommand
{
    /// <summary>
    /// Makes the verb and its step.
    /// </summary>
    /// <param name="api">How the step reaches the API.</param>
    public static Command Create(ApiConnection api)
    {
        return new Command("search", "Reads the stored searches.")
        {
            List(api),
        };
    }



    /// <summary>
    /// What <c>list</c> writes for one search: one line of tab-separated fields, the search's id, its
    /// owner, its status, its brand and its name.
    /// </summary>
    /// <param name="search">The search.</param>
    internal static string Line(SearchResponse search)
    {
        return string.Join
        (
            '\t',
            search.Id.ToString(),
            search.OwnerId.ToString(),
            search.Status.ToString(),
            search.Definition.Brand.ToString(),
            search.Definition.Name
        );
    }



    private static Command List(ApiConnection api)
    {
        var owner = new Option<Guid?>("--owner")
        {
            Description = "Only the searches of this person, by user id. Without it, every owner's searches are listed.",
        };

        var command = new Command("list", "Lists every owner's searches, one to a line: id, owner, status, brand and name, separated by tabs. Needs the Admin role to see other owners'.")
        {
            owner,
        };

        command.SetAction
        (
            (parsed, cancellationToken) => api.RunAsync
            (
                parsed.InvocationConfiguration,
                async (client, cancellation) =>
                {
                    var filter = new SearchFilter(OwnerId: parsed.GetValue(owner));

                    await EveryPage
                        .WriteAsync
                        (
                            parsed.InvocationConfiguration.Output,
                            (page, token) => client.Searches.ListAsync(filter, page, token),
                            Line,
                            cancellation
                        )
                        .ConfigureAwait(false);

                    return (int)ExitCode.Ok;
                },
                cancellationToken
            )
        );

        return command;
    }
}
