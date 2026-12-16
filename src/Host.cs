using System;
using System.Reflection;

// The resource host has a stable ABI and Windows file version. OTA updates replace the
// versioned logic in Bailu.Core.dll, never the newer personal host with the public stub.
[assembly: AssemblyTitle("白露桌宠")]
[assembly: AssemblyProduct("Bailu Desktop Pet")]
[assembly: AssemblyVersion("1.2.0.0")]
#if PERSONAL_HOST
[assembly: AssemblyFileVersion("1.2.0.1")]
#else
[assembly: AssemblyFileVersion("1.2.0.0")]
#endif
namespace Bailu {
    static class Host {
        [STAThread] static void Main(){Entry.Start();}
    }
}
