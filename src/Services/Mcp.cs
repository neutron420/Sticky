using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows;

partial class Sticky
{
    static readonly string[] ColorNames = { "lemon", "coral", "mint", "sky", "lavender", "peach", "sage", "rose" };
    static CancellationTokenSource mcpCancel;
    static string mcpLastCall = "";
    static Action refreshMcpStatus = delegate { };

    static string McpPipeName()
    {
        var sid = WindowsIdentity.GetCurrent().User.Value;
        return "StickyNotesMcp-" + sid + (isTestMode ? "-TEST-" + System.Diagnostics.Process.GetCurrentProcess().Id : "");
    }

    static string McpStatusText()
    {
        if (!data.McpEnabled)
            return "Off";
        string baseText = "Listening locally (current Windows user only)";
        return mcpLastCall.Length > 0 ? baseText + " · Last call: " + mcpLastCall : baseText;
    }

    static IDisposable AcquireStoreLock(int timeoutMs = 3000)
    {
        var name = "Local\\StickyStoreLock-" + WindowsIdentity.GetCurrent().User.Value + (isTestMode ? "-TEST-" + System.Diagnostics.Process.GetCurrentProcess().Id : "");
        var mutex = new Mutex(false, name);
        bool taken = false;
        try
        {
            taken = mutex.WaitOne(timeoutMs);
        }
        catch (AbandonedMutexException)
        {
            taken = true;
        }
        if (!taken)
        {
            mutex.Dispose();
            throw new TimeoutException("The Sticky library is busy. Retry after the other save finishes.");
        }
        return new LockScope(mutex, taken);
    }

    sealed class LockScope : IDisposable
    {
        readonly Mutex mutex;
        readonly bool taken;
        public LockScope(Mutex mutex, bool taken) { this.mutex = mutex; this.taken = taken; }
        public void Dispose()
        {
            if (taken)
                try { mutex.ReleaseMutex(); } catch { }
            mutex.Dispose();
        }
    }

    static PipeSecurity CurrentUserPipeSecurity()
    {
        var security = new PipeSecurity();
        var user = WindowsIdentity.GetCurrent().User;
        security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return security;
    }

    static void StartMcpServer()
    {
        if (mcpCancel != null)
            return;
        var cts = mcpCancel = new CancellationTokenSource();
        var pipeName = McpPipeName();
        var security = CurrentUserPipeSecurity();
        var thread = new Thread(() =>
        {
            while (!cts.IsCancellationRequested)
            {
                NamedPipeServerStream server = null;
                try
                {
                    server = new NamedPipeServerStream(
                        pipeName,
                        PipeDirection.InOut,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous,
                        65536,
                        65536,
                        security);
                    server.WaitForConnection();
                    if (cts.IsCancellationRequested)
                        break;
                    var utf8 = new UTF8Encoding(false);
                    string line;
                    using (var reader = new StreamReader(server, utf8, false, 8192, true))
                        line = reader.ReadLine();
                    if (!string.IsNullOrEmpty(line))
                    {
                        string response = null;
                        if (app != null)
                        {
                            app.Dispatcher.Invoke(new Action(() =>
                            {
                                response = HandleMcpJsonRpc(line, true);
                                refreshMcpStatus();
                            }));
                        }
                        else
                        {
                            response = HandleMcpJsonRpc(line, false);
                        }
                        if (response != null)
                        {
                            byte[] bytes = utf8.GetBytes(response + "\n");
                            server.Write(bytes, 0, bytes.Length);
                            server.Flush();
                        }
                    }
                }
                catch
                {
                    if (cts.IsCancellationRequested)
                        break;
                }
                finally
                {
                    if (server != null)
                        try { server.Dispose(); } catch { }
                }
            }
        })
        { IsBackground = true, Name = "StickyMcpPipe" };
        thread.Start();
        refreshMcpStatus();
    }

    static void StopMcpServer()
    {
        var cts = mcpCancel;
        if (cts == null)
            return;
        mcpCancel = null;
        cts.Cancel();
        try
        {
            using (var wake = new NamedPipeClientStream(".", McpPipeName(), PipeDirection.InOut))
                wake.Connect(150);
        }
        catch { }
        cts.Dispose();
        refreshMcpStatus();
    }

    static string CallMcpPipe(string requestLine, int timeoutMs = 2000)
    {
        var utf8 = new UTF8Encoding(false);
        using (var client = new NamedPipeClientStream(".", McpPipeName(), PipeDirection.InOut, PipeOptions.Asynchronous))
        {
            client.Connect(timeoutMs);
            byte[] payload = utf8.GetBytes(requestLine + "\n");
            client.Write(payload, 0, payload.Length);
            client.Flush();
            using (var reader = new StreamReader(client, utf8, false, 8192, true))
            {
                var response = reader.ReadLineAsync();
                if (!response.Wait(timeoutMs))
                    throw new TimeoutException("No reply from Sticky. Check the note before retrying.");
                if (response.Result == null) throw new IOException("Sticky disconnected.");
                return response.Result;
            }
        }
    }

    static bool IsStickyRunning()
    {
        Mutex existing;
        if (Mutex.TryOpenExisting("StickyDesktopFalse", out existing))
        {
            existing.Dispose();
            return true;
        }
        return false;
    }

    static int RunMcpStdio()
    {
        var utf8 = new UTF8Encoding(false);
        try
        {
            ResolveStorage();
            LoadLicense();
        }
        catch { }
        using (var stdin = new StreamReader(Console.OpenStandardInput(), utf8))
        using (var stdout = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true, NewLine = "\n" })
        {
            string line;
            while ((line = stdin.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                string response = DispatchMcpLine(line);
                if (response != null)
                    stdout.WriteLine(response);
            }
        }
        return 0;
    }

    static string DispatchMcpLine(string line)
    {
        Dictionary<string, object> req;
        try
        {
            req = json.Deserialize<Dictionary<string, object>>(line);
            if (req == null)
                return JsonRpcError(null, -32700, "Invalid JSON");
        }
        catch
        {
            return JsonRpcError(null, -32700, "Parse error");
        }
        string method = GetString(req, "method");
        object id = req.ContainsKey("id") ? req["id"] : null;
        if (id == null)
            return null;
        if (method == "initialize" || method == "ping" || method == "tools/list")
            return HandleMcpJsonRpc(line, false);
        if (IsStickyRunning())
        {
            try
            {
                return CallMcpPipe(line, 2500);
            }
            catch (TimeoutException ex)
            {
                return ToolError(id, ex.Message);
            }
            catch
            {
                return ToolError(id, "MCP is disabled in Sticky. Open Sticky → Settings → MCP and turn on the switch.");
            }
        }
        try
        {
            using (AcquireStoreLock())
            {
                data = File.Exists(db) ? ReadLibrary(db) : new Data();
                dirty = false;
                return HandleMcpJsonRpc(line, false);
            }
        }
        catch (Exception ex)
        {
            return ToolError(id, "Could not access Sticky notes: " + ex.Message);
        }
    }

    static Dictionary<string, object> ToolDef(string name, string description, Dictionary<string, object> properties, string[] required)
    {
        var schema = new Dictionary<string, object>
        {
            { "type", "object" },
            { "properties", properties }
        };
        if (required != null && required.Length > 0)
            schema["required"] = required;
        return new Dictionary<string, object>
        {
            { "name", name },
            { "description", description },
            { "inputSchema", schema }
        };
    }

    static Dictionary<string, object> Prop(string type, string description)
    {
        return new Dictionary<string, object> { { "type", type }, { "description", description } };
    }

    static object[] McpToolDefinitions()
    {
        return new object[]
        {
            ToolDef("list_notes", "List notes from Sticky with IDs, titles, colours, pinned state, and task progress.",
                new Dictionary<string, object>
                {
                    { "scope", Prop("string", "active, archived, tasks, or all (default: active)") },
                    { "limit", Prop("integer", "Maximum notes to return (default: 20, max: 100)") }
                }, null),
            ToolDef("search_notes", "Search Sticky notes by title, timestamp, or full body text.",
                new Dictionary<string, object>
                {
                    { "query", Prop("string", "Search query text") },
                    { "scope", Prop("string", "all, active, archived, or tasks (default: all)") }
                }, new[] { "query" }),
            ToolDef("get_note", "Read the full contents of a single Sticky note by ID or title.",
                new Dictionary<string, object>
                {
                    { "id", Prop("string", "Note ID") },
                    { "title", Prop("string", "Note title or label if ID is unknown") }
                }, null),
            ToolDef("create_note", "Create a new Sticky note (for example a session handoff, checklist, or due note).",
                new Dictionary<string, object>
                {
                    { "title", Prop("string", "Short note title") },
                    { "body", Prop("string", "Plain-text body; '- [ ] ' and '☐ ' render as checkboxes") },
                    { "due", Prop("string", "Optional due text placed on the top line, e.g. 'Tomorrow 10:00 AM'") },
                    { "color", Prop("string", "Optional pastel colour: lemon, coral, mint, sky, lavender, peach, sage, rose") },
                    { "pin", Prop("boolean", "Optional: pin note open on desktop") }
                }, new[] { "body" }),
            ToolDef("append_note", "Append text or checklist tasks to an existing Sticky note.",
                new Dictionary<string, object>
                {
                    { "id", Prop("string", "Note ID") },
                    { "title", Prop("string", "Note title or label if ID is unknown") },
                    { "text", Prop("string", "Text to append (newline separated)") },
                    { "as_tasks", Prop("boolean", "Prefix each non-empty line with a checkbox") }
                }, new[] { "text" }),
            ToolDef("toggle_task", "Check or uncheck a matching checklist item inside a Sticky note.",
                new Dictionary<string, object>
                {
                    { "id", Prop("string", "Note ID") },
                    { "title", Prop("string", "Note title or label if ID is unknown") },
                    { "task_text", Prop("string", "Text inside the task line to match") },
                    { "done", Prop("boolean", "true to check off, false to uncheck") }
                }, new[] { "task_text", "done" }),
            ToolDef("archive_note", "Archive a finished Sticky note (reversible in the Library; never deletes).",
                new Dictionary<string, object>
                {
                    { "id", Prop("string", "Note ID") },
                    { "title", Prop("string", "Note title or label if ID is unknown") }
                }, null)
        };
    }

    static string GetString(Dictionary<string, object> dict, string key)
    {
        if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
            return "";
        return Convert.ToString(dict[key]);
    }

    static bool GetBool(Dictionary<string, object> dict, string key, bool fallback = false)
    {
        if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
            return fallback;
        try { return Convert.ToBoolean(dict[key]); } catch { return fallback; }
    }

    static int GetInt(Dictionary<string, object> dict, string key, int fallback)
    {
        if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
            return fallback;
        try { return Convert.ToInt32(dict[key]); } catch { return fallback; }
    }

    static string JsonRpcResult(object id, object result)
    {
        return json.Serialize(new Dictionary<string, object>
        {
            { "jsonrpc", "2.0" },
            { "id", id },
            { "result", result }
        });
    }

    static string JsonRpcError(object id, int code, string message)
    {
        return json.Serialize(new Dictionary<string, object>
        {
            { "jsonrpc", "2.0" },
            { "id", id },
            { "error", new Dictionary<string, object> { { "code", code }, { "message", message } } }
        });
    }

    static string ToolResult(object id, object payload)
    {
        string text = payload is string ? (string)payload : json.Serialize(payload);
        return JsonRpcResult(id, new Dictionary<string, object>
        {
            { "content", new object[] { new Dictionary<string, object> { { "type", "text" }, { "text", text } } } }
        });
    }

    static string ToolError(object id, string message)
    {
        return JsonRpcResult(id, new Dictionary<string, object>
        {
            { "isError", true },
            { "content", new object[] { new Dictionary<string, object> { { "type", "text" }, { "text", message } } } }
        });
    }

    static Dictionary<string, object> NoteSummary(Note n, bool includeBody)
    {
        int total = n.Body.Count(c => c == '☐' || c == '☑');
        int done = n.Body.Count(c => c == '☑');
        var item = new Dictionary<string, object>
        {
            { "id", n.Id },
            { "title", n.Label() },
            { "color", ColorNames[n.Tint] },
            { "archived", n.Archived },
            { "pinned", n.Pinned },
            { "stamp", n.Stamp },
            { "done", done },
            { "total", total }
        };
        if (includeBody)
            item["body"] = n.Body;
        else
            item["preview"] = n.Body.Length > 140 ? n.Body.Substring(0, 140) + "…" : n.Body;
        return item;
    }

    static Note FindNoteForMcp(Dictionary<string, object> args)
    {
        string noteId = GetString(args, "id").Trim();
        if (noteId.Length > 0)
            return data.Notes.FirstOrDefault(n => n.Removed == 0 && string.Equals(n.Id, noteId, StringComparison.OrdinalIgnoreCase));
        string title = GetString(args, "title").Trim();
        if (title.Length > 0)
            return data.Notes.FirstOrDefault(n => n.Removed == 0 && string.Equals(n.Label(), title, StringComparison.OrdinalIgnoreCase))
                ?? data.Notes.FirstOrDefault(n => n.Removed == 0 && n.Label().IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0);
        return null;
    }

    static int ResolveColorIndex(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return -1;
        string lower = raw.Trim().ToLowerInvariant();
        for (int i = 0; i < ColorNames.Length; i++)
            if (ColorNames[i] == lower)
                return i;
        return -1;
    }

    // Keep the original Note reference alive for open editors and undo a failed
    // write before the next autosave can accidentally commit a rejected request.
    static void CommitMcp(Note note, Action apply)
    {
        bool pending = dirty, existed = data.Notes.Contains(note);
        string bodyBefore = note.Body;
        long modifiedBefore = note.Modified;
        bool archivedBefore = note.Archived, pinnedBefore = note.Pinned;
        try
        {
            apply();
            note.Touch();
            dirty = true;
            if (!Save(false)) throw new IOException("Sticky could not save the change. No note was updated.");
        }
        catch
        {
            if (!existed) data.Notes.Remove(note);
            note.Body = bodyBefore;
            note.Modified = modifiedBefore;
            note.Archived = archivedBefore;
            note.Pinned = pinnedBefore;
            dirty = pending;
            throw;
        }
    }

    static string HandleMcpJsonRpc(string line, bool isLiveUi)
    {
        Dictionary<string, object> req;
        try
        {
            req = json.Deserialize<Dictionary<string, object>>(line);
            if (req == null)
                return JsonRpcError(null, -32700, "Invalid JSON");
        }
        catch
        {
            return JsonRpcError(null, -32700, "Parse error");
        }
        string method = GetString(req, "method");
        object id = req.ContainsKey("id") ? req["id"] : null;
        if (id == null)
            return null;
        if (method == "initialize")
        {
            return JsonRpcResult(id, new Dictionary<string, object>
            {
                { "protocolVersion", "2024-11-05" },
                { "capabilities", new Dictionary<string, object> { { "tools", new Dictionary<string, object>() } } },
                { "serverInfo", new Dictionary<string, object> { { "name", "sticky" }, { "version", "0.5.1" } } }
            });
        }
        if (method == "ping")
            return JsonRpcResult(id, new Dictionary<string, object>());
        if (method == "tools/list")
            return JsonRpcResult(id, new Dictionary<string, object> { { "tools", McpToolDefinitions() } });
        if (method != "tools/call")
            return JsonRpcError(id, -32601, "Method not found: " + method);
        if (!data.McpEnabled)
            return ToolError(id, "MCP is disabled in Sticky. Open Sticky → Settings → MCP and turn on the switch.");
        var callParams = req.ContainsKey("params") ? req["params"] as Dictionary<string, object> : null;
        string name = GetString(callParams, "name");
        var args = callParams != null && callParams.ContainsKey("arguments") ? callParams["arguments"] as Dictionary<string, object> : new Dictionary<string, object>();
        if (args == null)
            args = new Dictionary<string, object>();
        mcpLastCall = DateTime.Now.ToShortTimeString() + " · " + name;
        try
        {
            switch (name)
            {
                case "list_notes":
                {
                    string scope = GetString(args, "scope").Trim().ToLowerInvariant();
                    if (scope.Length == 0) scope = "active";
                    int limit = Math.Max(1, Math.Min(100, GetInt(args, "limit", 20)));
                    var list = data.Notes.Where(n => n.Removed == 0 &&
                        (scope == "all" || (scope == "active" && !n.Archived) || (scope == "archived" && n.Archived) || (scope == "tasks" && n.Body.IndexOfAny(new[] { '☐', '☑' }) >= 0)))
                        .Take(limit).Select(n => NoteSummary(n, false)).ToArray();
                    return ToolResult(id, list);
                }
                case "search_notes":
                {
                    string q = GetString(args, "query").Trim();
                    string scope = GetString(args, "scope").Trim().ToLowerInvariant();
                    if (scope.Length == 0) scope = "all";
                    var list = data.Notes.Where(n => n.Removed == 0 &&
                        (scope == "all" || (scope == "active" && !n.Archived) || (scope == "archived" && n.Archived) || (scope == "tasks" && n.Body.IndexOfAny(new[] { '☐', '☑' }) >= 0)) &&
                        (n.Label() + " " + n.Stamp + " " + n.Body).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                        .Take(30).Select(n => NoteSummary(n, false)).ToArray();
                    return ToolResult(id, list);
                }
                case "get_note":
                {
                    var n = FindNoteForMcp(args);
                    if (n == null)
                        return ToolError(id, "Note not found.");
                    return ToolResult(id, NoteSummary(n, true));
                }
                case "create_note":
                {
                    if (!data.McpAllowWrite)
                        return ToolError(id, "MCP write access is turned off in Sticky Settings → MCP.");
                    if (!Allowed())
                        return ToolError(id, "Sticky requires an active licence to create new notes.");
                    string title = GetString(args, "title").Trim();
                    string content = NormalizeImportedTasks(GetString(args, "body").Replace("\r\n", "\n").Replace("\n", "\r\n"));
                    string due = GetString(args, "due").Trim();
                    if (due.Length > 0 && content.IndexOf(due, StringComparison.OrdinalIgnoreCase) < 0)
                        content = "Due: " + due + (content.Length > 0 ? "\r\n\r\n" + content : "");
                    int tint = ResolveColorIndex(GetString(args, "color"));
                    if (tint < 0)
                    {
                        tint = rng.Next(8);
                        if (data.Notes.Count > 0 && tint == data.Notes[0].Tint)
                            tint = (tint + 1) % 8;
                        if (data.ColorChoice > 0)
                            tint = data.ColorChoice - 1;
                    }
                    bool pin = GetBool(args, "pin", false);
                    var n = new Note
                    {
                        Modified = DateTime.UtcNow.Ticks,
                        Title = title,
                        Body = content,
                        Tint = tint,
                        Pinned = pin,
                        Stamp = DateTime.Now.ToString(new[] { "g", "dd MMM yyyy · HH:mm", "MMM d · h:mm tt", "yyyy-MM-dd HH:mm" }[data.DateStyle])
                    };
                    CommitMcp(n, () => data.Notes.Insert(0, n));
                    if (isLiveUi)
                    {
                        Refresh();
                        reload();
                        if (data.McpAnimate && !data.Reduced)
                        {
                            Open(n, false, true);
                            StreamNoteBody(n, "", n.Body);
                        }
                        else if (data.McpFocusOnCreate)
                        {
                            Open(n, false, true);
                        }
                    }
                    return ToolResult(id, NoteSummary(n, true));
                }
                case "append_note":
                {
                    if (!data.McpAllowWrite)
                        return ToolError(id, "MCP write access is turned off in Sticky Settings → MCP.");
                    var n = FindNoteForMcp(args);
                    if (n == null)
                        return ToolError(id, "Note not found.");
                    string raw = GetString(args, "text");
                    if (raw.Trim().Length == 0)
                        return ToolError(id, "text cannot be empty.");
                    bool asTasks = GetBool(args, "as_tasks", false);
                    var lines = raw.Replace("\r\n", "\n").Split('\n')
                        .Select(l => asTasks && l.Trim().Length > 0 && !l.TrimStart().StartsWith("☐") && !l.TrimStart().StartsWith("☑") ? "☐ " + l.Trim() : NormalizeImportedTasks(l));
                    string chunk = string.Join("\r\n", lines);
                    string previousBody = n.Body;
                    string startPrefix = n.Body.Length == 0 ? "" : n.Body.TrimEnd('\r', '\n') + "\r\n";
                    CommitMcp(n, () => n.Body = startPrefix + chunk);
                    if (isLiveUi)
                    {
                        if (data.McpAnimate && !data.Reduced)
                        {
                            bool wasOpen = openBodies.ContainsKey(n.Id);
                            if (!wasOpen)
                                Open(n, false, true);
                            string streamFrom = n.Body.StartsWith(startPrefix, StringComparison.Ordinal) ? startPrefix
                                : (n.Body.StartsWith(previousBody, StringComparison.Ordinal) ? previousBody : "");
                            StreamNoteBody(n, wasOpen ? streamFrom : "", n.Body);
                        }
                        else if (openBodies.ContainsKey(n.Id))
                        {
                            openBodies[n.Id].Text = n.Body;
                            openBodies[n.Id].CaretIndex = openBodies[n.Id].Text.Length;
                        }
                        Refresh();
                        reload();
                    }
                    return ToolResult(id, NoteSummary(n, true));
                }
                case "toggle_task":
                {
                    if (!data.McpAllowWrite)
                        return ToolError(id, "MCP write access is turned off in Sticky Settings → MCP.");
                    var n = FindNoteForMcp(args);
                    if (n == null)
                        return ToolError(id, "Note not found.");
                    string target = GetString(args, "task_text").Trim();
                    bool done = GetBool(args, "done", true);
                    if (target.Length == 0)
                        return ToolError(id, "task_text cannot be empty.");
                    var lines = n.Body.Replace("\r\n", "\n").Split('\n');
                    bool matched = false;
                    int matchedLineIdx = -1;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string trimmed = lines[i].TrimStart();
                        if ((trimmed.StartsWith("☐") || trimmed.StartsWith("☑")) && trimmed.IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            int boxIdx = lines[i].IndexOfAny(new[] { '☐', '☑' });
                            lines[i] = lines[i].Substring(0, boxIdx) + (done ? "☑" : "☐") + lines[i].Substring(boxIdx + 1);
                            matched = true;
                            matchedLineIdx = i;
                            break;
                        }
                    }
                    if (!matched)
                        return ToolError(id, "No matching task found in that note.");
                    CommitMcp(n, () => n.Body = string.Join("\r\n", lines));
                    int logicalOffset = 0;
                    for (int i = 0; i < matchedLineIdx; i++)
                        logicalOffset += lines[i].Length + 2;
                    if (isLiveUi)
                    {
                        if (data.McpAnimate && !data.Reduced && !openBodies.ContainsKey(n.Id))
                            Open(n, false, true);
                        if (openBodies.ContainsKey(n.Id))
                        {
                            FinishStream(n.Id);
                            openBodies[n.Id].Text = n.Body;
                            if (done && data.McpAnimate && !data.Reduced)
                                AnimateTaskLineAt(n, logicalOffset);
                        }
                        Refresh();
                        reload();
                    }
                    return ToolResult(id, NoteSummary(n, true));
                }
                case "archive_note":
                {
                    if (!data.McpAllowWrite)
                        return ToolError(id, "MCP write access is turned off in Sticky Settings → MCP.");
                    var n = FindNoteForMcp(args);
                    if (n == null)
                        return ToolError(id, "Note not found.");
                    CommitMcp(n, delegate { n.Archived = true; n.Pinned = false; });
                    if (isLiveUi)
                    {
                        CloseSpecificNote(n, false);
                        Refresh();
                        reload();
                    }
                    return ToolResult(id, NoteSummary(n, false));
                }
                default:
                    return JsonRpcError(id, -32601, "Unknown tool: " + name);
            }
        }
        catch (Exception ex)
        {
            return ToolError(id, ex.Message);
        }
    }
}
