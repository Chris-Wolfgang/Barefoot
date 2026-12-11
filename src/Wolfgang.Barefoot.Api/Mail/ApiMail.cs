using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// How the API hands mail over: <see cref="MailOptions"/> and the one <see cref="ISmtpClient"/>.
/// </summary>
internal static class ApiMail
{
    /// <summary>
    /// Binds <see cref="MailOptions"/>, checked by <see cref="MailOptionsValidator"/> when the host
    /// starts, and registers <see cref="PickupFolderMailClient"/> as the mail client. A pickup folder
    /// that is not set is refused when a message is handed over, with the key named, so a host that
    /// mails nothing needs none.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    public static IServiceCollection AddMail(this IServiceCollection services)
    {
        // AddOptions refuses a missing collection, naming it.
        services
            .AddOptions<MailOptions>()
            .BindConfiguration(MailOptions.SectionName)
            .ValidateOnStart();

        return services
            .AddSingleton<IValidateOptions<MailOptions>, MailOptionsValidator>()
            .AddSingleton<ISmtpClient, PickupFolderMailClient>();
    }
}
