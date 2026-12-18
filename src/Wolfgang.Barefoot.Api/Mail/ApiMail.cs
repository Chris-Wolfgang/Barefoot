using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// How the API hands mail over: <see cref="MailOptions"/>, <see cref="SmtpOptions"/> and the one
/// <see cref="ISmtpClient"/>.
/// </summary>
internal static class ApiMail
{
    /// <summary>
    /// Binds <see cref="MailOptions"/> and <see cref="SmtpOptions"/>, checked by
    /// <see cref="MailOptionsValidator"/> and <see cref="SmtpOptionsValidator"/> when the host starts,
    /// and registers the mail client: <see cref="SmtpMailClient"/> when <see cref="SmtpOptions.Host"/>
    /// is set, <see cref="PickupFolderMailClient"/> otherwise. A pickup folder that is not set is
    /// refused when a message is handed over, with the key named, so a host that mails nothing needs
    /// none.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    public static IServiceCollection AddMail(this IServiceCollection services)
    {
        // AddOptions refuses a missing collection, naming it.
        services
            .AddOptions<MailOptions>()
            .BindConfiguration(MailOptions.SectionName)
            .ValidateOnStart();

        services
            .AddOptions<SmtpOptions>()
            .BindConfiguration(SmtpOptions.SectionName)
            .ValidateOnStart();

        return services
            .AddSingleton<IValidateOptions<MailOptions>, MailOptionsValidator>()
            .AddSingleton<IValidateOptions<SmtpOptions>, SmtpOptionsValidator>()
            .AddSingleton<PickupFolderMailClient>()
            .AddSingleton<SmtpMailClient>()
            .AddSingleton(Client);
    }



    /// <summary>
    /// The mail client the configuration chooses: the mail server when it names one, the pickup
    /// folder otherwise.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    internal static ISmtpClient Client(IServiceProvider services)
    {
        return services.GetRequiredService<IOptions<SmtpOptions>>().Value.Host is null
            ? services.GetRequiredService<PickupFolderMailClient>()
            : services.GetRequiredService<SmtpMailClient>();
    }
}
