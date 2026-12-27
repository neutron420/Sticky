using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using Forms = System.Windows.Forms;

partial class Sticky
{
    public class Change
    {
        public Note Item;
        public List<string> Parents;
        public long Time;
    }

    const string SyncEncPrefix = "STKYENC1:";
    static string SyncKeyFile
    {
        get { return Path.Combine(folder, "sync.key"); }
    }

    static string LoadSyncPassphrase()
    {
        try
        {
            if (!File.Exists(SyncKeyFile))
                return null;
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(SyncKeyFile), null, DataProtectionScope.CurrentUser));
        }
        catch
        {
            return null;
        }
    }

    static void SaveSyncPassphrase(string passphrase)
    {
        Directory.CreateDirectory(folder);
        if (string.IsNullOrEmpty(passphrase))
        {
            if (File.Exists(SyncKeyFile))
                File.Delete(SyncKeyFile);
            data.SyncEncrypted = false;
        }
        else
        {
            File.WriteAllBytes(SyncKeyFile, ProtectedData.Protect(Encoding.UTF8.GetBytes(passphrase), null, DataProtectionScope.CurrentUser));
            data.SyncEncrypted = true;
        }
        dirty = true;
    }

    static string EncryptSyncPayload(string plain, string passphrase)
    {
        byte[] salt = new byte[16];
        byte[] iv = new byte[16];
        using (var random = RandomNumberGenerator.Create())
        {
            random.GetBytes(salt);
            random.GetBytes(iv);
        }
        byte[] derived;
        using (var kdf = new Rfc2898DeriveBytes(passphrase, salt, 25000))
            derived = kdf.GetBytes(64);
        byte[] encKey = new byte[32], macKey = new byte[32];
        Buffer.BlockCopy(derived, 0, encKey, 0, 32);
        Buffer.BlockCopy(derived, 32, macKey, 0, 32);
        byte[] cipher;
        using (var aes = new AesManaged { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = encKey, IV = iv })
        using (var enc = aes.CreateEncryptor())
        {
            byte[] input = Encoding.UTF8.GetBytes(plain);
            cipher = enc.TransformFinalBlock(input, 0, input.Length);
        }
        byte[] macInput = new byte[salt.Length + iv.Length + cipher.Length];
        Buffer.BlockCopy(salt, 0, macInput, 0, salt.Length);
        Buffer.BlockCopy(iv, 0, macInput, salt.Length, iv.Length);
        Buffer.BlockCopy(cipher, 0, macInput, salt.Length + iv.Length, cipher.Length);
        byte[] mac;
        using (var hmac = new HMACSHA256(macKey))
            mac = hmac.ComputeHash(macInput);
        byte[] packet = new byte[salt.Length + iv.Length + mac.Length + cipher.Length];
        Buffer.BlockCopy(salt, 0, packet, 0, 16);
        Buffer.BlockCopy(iv, 0, packet, 16, 16);
        Buffer.BlockCopy(mac, 0, packet, 32, 32);
        Buffer.BlockCopy(cipher, 0, packet, 64, cipher.Length);
        return SyncEncPrefix + Convert.ToBase64String(packet);
    }

    static string DecryptSyncPayload(string payload, string passphrase)
    {
        if (string.IsNullOrEmpty(passphrase))
            throw new IOException("Sync passphrase required");
        byte[] packet = Convert.FromBase64String(payload.Substring(SyncEncPrefix.Length));
        if (packet.Length < 65)
            throw new IOException("Corrupt encrypted sync record");
        byte[] salt = new byte[16], iv = new byte[16], mac = new byte[32];
        byte[] cipher = new byte[packet.Length - 64];
        Buffer.BlockCopy(packet, 0, salt, 0, 16);
        Buffer.BlockCopy(packet, 16, iv, 0, 16);
        Buffer.BlockCopy(packet, 32, mac, 0, 32);
        Buffer.BlockCopy(packet, 64, cipher, 0, cipher.Length);
        byte[] derived;
        using (var kdf = new Rfc2898DeriveBytes(passphrase, salt, 25000))
            derived = kdf.GetBytes(64);
        byte[] encKey = new byte[32], macKey = new byte[32];
        Buffer.BlockCopy(derived, 0, encKey, 0, 32);
        Buffer.BlockCopy(derived, 32, macKey, 0, 32);
        byte[] macInput = new byte[salt.Length + iv.Length + cipher.Length];
        Buffer.BlockCopy(salt, 0, macInput, 0, 16);
        Buffer.BlockCopy(iv, 0, macInput, 16, 16);
        Buffer.BlockCopy(cipher, 0, macInput, 32, cipher.Length);
        byte[] expected;
        using (var hmac = new HMACSHA256(macKey))
            expected = hmac.ComputeHash(macInput);
        int diff = 0;
        for (int i = 0; i < 32; i++)
            diff |= expected[i] ^ mac[i];
        if (diff != 0)
            throw new IOException("Wrong sync passphrase or modified file");
        using (var aes = new AesManaged { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = encKey, IV = iv })
        using (var dec = aes.CreateDecryptor())
            return Encoding.UTF8.GetString(dec.TransformFinalBlock(cipher, 0, cipher.Length));
    }

    static Change ReadChangeFile(string path, string passphrase)
    {
        string raw = File.ReadAllText(path);
        if (raw.StartsWith(SyncEncPrefix, StringComparison.Ordinal))
            raw = DecryptSyncPayload(raw, passphrase);
        return json.Deserialize<Change>(raw);
    }

    static int PruneSyncHistory(string root)
    {
        if (data.SyncRetentionDays <= 0 || !Directory.Exists(root))
            return 0;
        var keep = new HashSet<string>(data.Notes.Where(n => !string.IsNullOrEmpty(n.Version)).Select(n => n.Version));
        DateTime cutoff = DateTime.UtcNow.AddDays(-data.SyncRetentionDays);
        int removed = 0;
        foreach (var path in Directory.GetFiles(root, "*.sticky"))
        {
            string id = Path.GetFileNameWithoutExtension(path);
            if (keep.Contains(id))
                continue;
            try
            {
                if (File.GetLastWriteTimeUtc(path) < cutoff)
                {
                    File.Delete(path);
                    removed++;
                }
            }
            catch { }
        }
        return removed;
    }

    static string Fingerprint(Note n)
    {
        using (var sha = SHA256.Create())
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(json.Serialize(new[] { n.Body, n.Title, n.Stamp, n.Tint.ToString(), n.Archived.ToString(), n.Removed.ToString() }))));
    }

    static void Push(string root, Note n, string passphrase)
    {
        string hash = Fingerprint(n);
        if (n.Snapshot == hash)
            return;
        string old = n.Version, previous = n.Snapshot;
        n.Version = Guid.NewGuid().ToString("N");
        n.Snapshot = hash;
        try
        {
            var change = new Change
            {
                Item = n,
                Time = n.Modified > 0 ? n.Modified : DateTime.UtcNow.Ticks,
                Parents = new List<string> { old }
            };
            string serialized = json.Serialize(change);
            if (data.SyncEncrypted && !string.IsNullOrEmpty(passphrase))
                serialized = EncryptSyncPayload(serialized, passphrase);
            string file = Path.Combine(root, n.Version + ".sticky");
            File.WriteAllText(file + ".part", serialized);
            File.Move(file + ".part", file);
            data.Seen.Add(n.Version);
            dirty = true;
        }
        catch
        {
            n.Version = old;
            n.Snapshot = previous;
            throw;
        }
    }

    static bool syncing;
    static string syncStatus = "Off";
    static void SyncNow()
    {
        if (!data.Sync || syncing || !Allowed())
            return;
        syncing = true;
        try
        {
            if (!Directory.Exists(data.SyncPath))
                throw new IOException("Folder unavailable");
            string passphrase = LoadSyncPassphrase();
            if (data.SyncEncrypted && string.IsNullOrEmpty(passphrase))
                throw new IOException("Enter your sync passphrase in Settings");
            string root = Path.Combine(data.SyncPath, "Sticky Sync");
            Directory.CreateDirectory(root);
            foreach (Note n in data.Notes)
                Push(root, n, passphrase);
            var seen = new HashSet<string>(data.Seen);
            var changes = new List<Change>();
            foreach (var path in Directory.GetFiles(root, "*.sticky"))
            {
                if (seen.Contains(Path.GetFileNameWithoutExtension(path)))
                    continue;
                var c = ReadChangeFile(path, passphrase);
                if (c == null || c.Item == null || c.Parents == null || c.Item.Version != Path.GetFileNameWithoutExtension(path) || c.Item.Tint < 0 || c.Item.Tint > 7 || c.Item.Body == null || c.Item.Title == null || c.Item.Stamp == null || c.Item.Id == null || c.Item.Snapshot != Fingerprint(c.Item))
                    throw new IOException("Invalid sync record");
                changes.Add(c);
            }

            bool changed = false;
            foreach (var c in changes.OrderBy(x => x.Time))
            {
                var incoming = c.Item;
                if (incoming.Modified == 0)
                    incoming.Modified = c.Time;
                var local = data.Notes.Find(n => n.Id == incoming.Id);
                if (local != null && openNotes.ContainsKey(local.Id))
                    continue;
                if (local != null && !c.Parents.Contains(local.Version) && local.Snapshot != incoming.Snapshot)
                {
                    var path = Path.Combine(root, local.Version + ".sticky");
                    long stamp = File.Exists(path) ? ReadChangeFile(path, passphrase).Time : 0;
                    bool newer = c.Time > stamp || (c.Time == stamp && string.CompareOrdinal(incoming.Version, local.Version) > 0);
                    Note loser = newer ? local : incoming;
                    if (loser.Removed == 0 && !data.Notes.Any(n => n.Id == loser.Version))
                    {
                        var copy = json.Deserialize<Note>(json.Serialize(loser));
                        copy.Id = loser.Version;
                        copy.Title = copy.Label() + " (conflict copy)";
                        copy.Version = "";
                        copy.Snapshot = "";
                        data.Notes.Insert(0, copy);
                    }

                    if (!newer)
                        incoming = local;
                }

                if (local != null)
                    data.Notes.Remove(local);
                data.Notes.Insert(0, incoming);
                data.Seen.Add(c.Item.Version);
                dirty = changed = true;
            }

            PruneSyncHistory(root);

            if (changed)
            {
                Expire();
                Refresh();
                reload();
            }

            Save();
            syncStatus = "Last sync " + DateTime.Now.ToShortTimeString();
        }
        catch (Exception e)
        {
            syncStatus = "Sync paused · " + e.Message;
        }
        finally
        {
            syncing = false;
            refreshSyncStatus();
        }
    }

    static void MergeNotes(Data imported)
    {
        foreach (var note in imported.Notes.Where(x => x.Removed == 0).Reverse())
        {
            var existing = data.Notes.FirstOrDefault(x => x.Id == note.Id);
            Note keep = note;
            if (existing != null)
            {
                keep = existing;
                if (existing.Modified > 0 && note.Modified > existing.Modified)
                {
                    CloseSpecificNote(existing);
                    existing.Body = note.Body;
                    existing.Title = note.Title;
                    existing.Stamp = note.Stamp;
                    existing.Tint = note.Tint;
                    existing.Archived = note.Archived;
                    existing.Modified = note.Modified;
                    existing.Removed = 0;
                }
                else if ((existing.Modified == 0 || note.Modified == 0 || existing.Modified == note.Modified)
                    && Fingerprint(existing) != Fingerprint(note))
                {
                    string name = note.Label() + " (imported)";
                    if (!data.Notes.Any(x => x.Body == note.Body && x.Title == name))
                    {
                        note.Id = Guid.NewGuid().ToString("N");
                        note.Title = name;
                        keep = note;
                    }
                }
            }
            if (keep == note) { keep.Version = ""; keep.Snapshot = ""; }
            else data.Notes.Remove(keep);
            data.Notes.Insert(0, keep);
        }
        dirty = true;
    }

    static void MergeLibrary()
    {
        if (!Allowed())
        {
            Settings();
            return;
        }

        var d = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Sticky library|*.json;*.bak"
        };
        if (d.ShowDialog() != true)
            return;
        try
        {
            var imported = ReadLibrary(d.FileName);
            if (!Save())
                return;
            if (File.Exists(db))
                File.Copy(db, db + ".before-merge-" + DateTime.UtcNow.Ticks);
            MergeNotes(imported);
            Save();
            Refresh();
            reload();
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message, "Could not merge library");
        }
    }

    static void Export(IEnumerable<Note> items)
    {
        var notes = items.ToList();
        if (notes.Count == 0)
            return;
        using (var dialog = new Forms.FolderBrowserDialog
        {
            Description = "Choose a folder for Markdown files"
        })
        {
            if (dialog.ShowDialog() != Forms.DialogResult.OK)
                return;
            try
            {
                foreach (var n in notes)
                {
                    string name = string.Concat(n.Label().Take(65).Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim(' ', '.');
                    if (name.Length == 0)
                        name = "Note";
                    string file = Path.Combine(dialog.SelectedPath, name + ".md");
                    int i = 1;
                    while (File.Exists(file))
                        file = Path.Combine(dialog.SelectedPath, name + " (" + (++i) + ").md");
                    using (var writer = new StreamWriter(new FileStream(file, FileMode.CreateNew)))
                        writer.Write(n.Body.Replace("☐ ", "- [ ] ").Replace("☑ ", "- [x] "));
                }
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, "Export");
            }
        }
    }
}
