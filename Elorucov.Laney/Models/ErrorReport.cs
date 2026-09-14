namespace Elorucov.Laney.Models {
    public sealed class ErrorReport {
        public string HResult { get; private set; }
        public string Message { get; private set; }
        public string StackTrace { get; private set; }
        public long VKUser { get; private set; }
        public int AppBuild { get; private set; }
        public int OSBuild { get; private set; }
        public string AppArch { get; private set; }
        public string DeviceType { get; private set; }
        public int UserInteractionMode { get; private set; }
        public string Comment { get; private set; }
        public bool DebugMenuUsed { get; private set; }

        public ErrorReport(int hr, string message, string stacktrace,
            long vkid, int appbuild, int osbuild, string arch,
            string dtype, int uim, string comment, bool lolkek) {
            HResult = "0x" + hr.ToString("x8");
            Message = message;
            StackTrace = stacktrace;
            VKUser = vkid;
            AppBuild = appbuild;
            OSBuild = osbuild;
            AppArch = arch;
            DeviceType = dtype;
            UserInteractionMode = uim;
            Comment = comment;
            DebugMenuUsed = lolkek;
        }
    }
}