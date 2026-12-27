using System;
using System.IO;
using System.Net;
using System.Windows;
using System.Security.Cryptography;

partial class Sticky
{
    public class Release
    {
        public string version { get; set; }
        public string installer { get; set; }
        public string signature { get; set; }
    }

    static bool checking;
    static async void Updates(bool manual)
    {
        if (Config.Feed.Length == 0)
        {
            if (manual)
                MessageBox.Show("This preview has no release feed. Install new builds from the dist folder.", "Sticky");
            return;
        }

        if (checking || (!manual && (!data.Updates || data.LastCheck > DateTime.UtcNow.AddDays(-1).Ticks)))
            return;
        checking = true;
        try
        {
            using (var client = new WebClient())
            {
                var release = json.Deserialize<Release>(await client.DownloadStringTaskAsync(new Uri(Config.Feed)));
                var version = Version.Parse(release.version);
                var url = new Uri(release.installer);
                if (url.Scheme != "https")
                    throw new InvalidDataException();
                data.LastCheck = DateTime.UtcNow.Ticks;
                dirty = true;
                if (version <= typeof(Sticky).Assembly.GetName().Version)
                {
                    if (manual)
                        MessageBox.Show("Sticky is up to date.");
                    return;
                }

                if (MessageBox.Show("Download and run the installer for Sticky " + version + "?", "Update Sticky", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                    return;
                byte[] content = await client.DownloadDataTaskAsync(url);
                using (var rsa = new RSACryptoServiceProvider())
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.FromXmlString(Config.PublicKey);
                    if (!rsa.VerifyData(content, CryptoConfig.MapNameToOID("SHA256"), Convert.FromBase64String(release.signature)))
                        throw new InvalidDataException("The installer signature was not accepted.");
                }

                if (!Save())
                    return;
                var path = Path.Combine(folder, "Sticky-" + Guid.NewGuid().ToString("N") + ".exe");
                using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read))
                {
                    file.Write(content, 0, content.Length);
                    file.Flush(true);
                    System.Diagnostics.Process.Start(path);
                }

                Quit();
            }
        }
        catch (Exception e)
        {
            if (manual)
                MessageBox.Show(e.Message, "Sticky update failed");
        }
        finally
        {
            checking = false;
        }
    }
}
