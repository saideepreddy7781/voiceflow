namespace Dictora.Linux;

/// <summary>Desktop notifications through notify-send. If it isn't installed the message goes to the log instead.</summary>
public sealed class NotifySendNotifier(ICommandRunner run) : INotifier
{
    public void Notify(string title, string body)
    {
        if (!run.Exists("notify-send"))
        {
            Console.Error.WriteLine($"{title}: {body}");
            return;
        }
        _ = run.RunAsync("notify-send", ["--app-name=Dictora", "--expire-time=2500", "--", title, body]);
    }
}
