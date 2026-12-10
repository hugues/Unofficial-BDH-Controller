// Custom actions of the BDH Enhanced Controls MSI. Each function returns 1 (success).

var SIMHUB_EXE = "SimHubWPF.exe";

function simHubPath() {
    var fso = new ActiveXObject("Scripting.FileSystemObject");
    return fso.BuildPath(Session.Property("INSTALLFOLDER"), SIMHUB_EXE);
}

// Sets SIMHUBFOUND when the selected folder contains SimHub's executable.
function CheckSimHub() {
    var found = false;
    try {
        var fso = new ActiveXObject("Scripting.FileSystemObject");
        found = Session.Property("INSTALLFOLDER") != "" && fso.FileExists(simHubPath());
    } catch (e) { }
    Session.Property("SIMHUBFOUND") = found ? "1" : "";
    return 1;
}

// Asks a running SimHub to exit (-exit) and waits for it, so files are not locked.
function StopSimHub() {
    try {
        var exe = simHubPath();
        var shell = new ActiveXObject("WScript.Shell");
        var wmi = GetObject("winmgmts:\\\\.\\root\\CIMV2");
        var query = "SELECT ProcessId FROM Win32_Process WHERE ExecutablePath = '" +
            exe.replace(/\\/g, "\\\\").replace(/'/g, "\\'") + "'";
        var running = function () {
            return !(new Enumerator(wmi.ExecQuery(query))).atEnd();
        };
        if (running()) {
            Session.Property("SIMHUBWASRUNNING") = "1";
            shell.Run('"' + exe + '" -exit', 0, true);
            for (var i = 0; i < 60 && running(); i++) {
                shell.Run("cmd /c ping -n 2 127.0.0.1 >nul", 0, true);
            }
        }
    } catch (e) { }
    return 1;
}

// Deferred: deletes this plugin's settings files; CustomActionData is SimHub's PluginsData\Common folder.
function RemovePluginSettings() {
    try {
        var fso = new ActiveXObject("Scripting.FileSystemObject");
        var dir = Session.Property("CustomActionData");
        if (dir != "" && fso.FolderExists(dir)) {
            var files = new Enumerator(fso.GetFolder(dir).Files);
            for (; !files.atEnd(); files.moveNext()) {
                if (/^(BdhExternalControlsPlugin|User\.BDHExternalControls)\./i.test(files.item().Name)) {
                    fso.DeleteFile(files.item().Path, true);
                }
            }
        }
    } catch (e) { }
    return 1;
}
