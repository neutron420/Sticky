using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Net;
using System.Text;
using System.Security.Cryptography;
using System.Threading.Tasks;

partial class Sticky
{
    class Ticket
    {
        public string Key, Id;
        public long Checked;
    }

    static Ticket license;
    static bool busy;
    static string file
    {
        get
        {
            return Path.Combine(folder, "activation.bin");
        }
    }

    static bool Allowed()
    {
#if PREVIEW
        return true;
#else
        return license != null;
#endif
    }

    static bool IsValidationSuccess(Dictionary<string, object> result)
    {
        if (result == null)
            return false;
        if (result.ContainsKey("valid"))
        {
            try
            {
                if (!Convert.ToBoolean(result["valid"]))
                    return false;
            }
            catch
            {
                return false;
            }
        }
        else if (!result.ContainsKey("status"))
        {
            return false;
        }
        if (result.ContainsKey("status") && !string.Equals(Convert.ToString(result["status"]), "granted", StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    static string DeviceLabel()
    {
        string os = "Windows PC";
        try
        {
            var build = Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0") ?? "0");
            os = build >= 22000 ? "Windows 11 PC" : build >= 10240 ? "Windows 10 PC" : "Windows PC";
        }
        catch { }
        string tag = "";
        try
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(Environment.MachineName + "|" + Environment.UserName));
                tag = " · " + BitConverter.ToString(hash, 0, 2).Replace("-", "");
            }
        }
        catch { }
        return os + tag;
    }

    static void LoadLicense()
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        if (File.Exists(file))
            try
            {
                license = json.Deserialize<Ticket>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)));
            }
            catch
            {
                license = null;
            }
    }

    static void Store(Ticket t)
    {
        Directory.CreateDirectory(folder);
        if (t == null)
        {
            if (File.Exists(file))
                File.Delete(file);
        }
        else
            File.WriteAllBytes(file, ProtectedData.Protect(Encoding.UTF8.GetBytes(json.Serialize(t)), null, DataProtectionScope.CurrentUser));
        license = t;
    }

    static async Task<Dictionary<string, object>> Post(string method, Ticket t)
    {
        var payload = new Dictionary<string, string>
        {
            { "key", t.Key },
            { "organization_id", Config.Org }
        };
        if (method == "activate")
            payload.Add("label", DeviceLabel());
        else if (t.Id != null)
            payload.Add("activation_id", t.Id);
        if (method == "validate")
            payload.Add("benefit_id", Config.Benefit);
        using (var c = new WebClient())
        {
            c.Headers["Content-Type"] = "application/json";
            string result = await c.UploadStringTaskAsync(new Uri("https://api.polar.sh/v1/customer-portal/license-keys/" + method), "POST", json.Serialize(payload));
            return method == "deactivate" ? null : json.Deserialize<Dictionary<string, object>>(result);
        }
    }

    static string FriendlyLicenseError(Exception ex)
    {
        var web = ex as WebException;
        if (web != null)
        {
            var response = web.Response as HttpWebResponse;
            if (response != null)
            {
                int code = (int)response.StatusCode;
                if (code == 403)
                    return "All 3 PC slots for this key are in use, or the key is restricted. Remove an old PC in the Polar customer portal and try again.";
                if (code == 404)
                    return "Licence key not found for this product. Check that you copied the full key.";
            }
            return "Could not reach Polar. Check your internet connection and try again.";
        }
        return !string.IsNullOrWhiteSpace(ex.Message) ? ex.Message : "Could not update activation. Check your key and connection.";
    }

    static async void Check()
    {
        if (Config.Org.Length == 0 || license == null || busy || license.Checked > DateTime.UtcNow.AddDays(-7).Ticks)
            return;
        busy = true;
        try
        {
            var valid = await Post("validate", license);
            if (!IsValidationSuccess(valid))
            {
                Store(null);
                return;
            }
            license.Checked = DateTime.UtcNow.Ticks;
            Store(license);
        }
        catch (WebException ex)
        {
            var response = ex.Response as HttpWebResponse;
            if (response != null && (response.StatusCode == HttpStatusCode.Forbidden || response.StatusCode == HttpStatusCode.NotFound))
                try { Store(null); } catch { }
        }
        catch { }
        finally
        {
            busy = false;
        }
    }

    static void LicensePanel(StackPanel p)
    {
        p.Children.Add(new TextBlock { Text = "Lifetime licence", FontSize = 19, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 20, 0, 6) });
        var info = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = Config.Org.Length == 0 ? "Development build · Unlocked on this PC.\nPolar activation is not configured." : license == null ? "One purchase · Up to 3 PCs. Enter your key." : "Activated on this PC."
        };
        p.Children.Add(info);
        if (Config.Org.Length == 0)
            return;
        var key = new TextBox
        {
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Padding = new Thickness(4, 2, 4, 2),
            FontSize = 13,
            IsEnabled = license == null
        };
        p.Children.Add(new Border
        {
            Background = Brushes.White,
            BorderBrush = B("#DFDCD8"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 12, 0, 6),
            Child = key
        });
        p.Children.Add(new TextBlock
        {
            Text = "Lost your key? Retrieve it from the Polar customer portal using your purchase email.",
            FontSize = 12,
            Foreground = B("#6A6475"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        });
        var button = new Button
        {
            Content = license == null ? "Activate" : "Remove from this PC",
            Padding = new Thickness(12, 7, 12, 7),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        p.Children.Add(button);
        button.Click += async delegate
        {
            if (busy)
                return;
            busy = true;
            button.IsEnabled = false;
            try
            {
                if (license == null)
                {
                    string raw = key.Text.Trim();
                    if (raw.Length == 0)
                        throw new InvalidOperationException("Paste your licence key first.");
                    var ticket = new Ticket
                    {
                        Key = raw,
                        Checked = DateTime.UtcNow.Ticks
                    };
                    var validation = await Post("validate", ticket);
                    if (!IsValidationSuccess(validation))
                        throw new InvalidOperationException("That key is invalid, expired, or has been revoked.");
                    var result = await Post("activate", ticket);
                    if (result == null || !result.ContainsKey("id"))
                        throw new InvalidOperationException("Polar did not return an activation ID.");
                    ticket.Id = Convert.ToString(result["id"]);
                    bool saved = false;
                    try
                    {
                        Store(ticket);
                        saved = true;
                    }
                    catch { }

                    if (!saved)
                    {
                        try { await Post("deactivate", ticket); } catch { }
                        throw new IOException("Could not save activation on this PC.");
                    }
                }
                else
                {
                    await Post("deactivate", license);
                    Store(null);
                }

                Window.GetWindow(p).Close();
                Settings();
            }
            catch (Exception ex)
            {
                info.Text = FriendlyLicenseError(ex);
            }
            finally
            {
                button.IsEnabled = true;
                busy = false;
            }
        };
    }
}
