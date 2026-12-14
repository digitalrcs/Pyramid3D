// Parser-readable build identity in the managed assembly. The bundle version
// remains in globalgamemanagers. QA and Steam builds cannot feed the installer.
using System.Reflection;

#if PYRAMID_QA
[assembly: AssemblyMetadata("Pyramid3D", "Pyramid3D.BuildChannel=qa")]
#elif STEAM_BUILD
[assembly: AssemblyMetadata("Pyramid3D", "Pyramid3D.BuildChannel=steam")]
#else
[assembly: AssemblyMetadata("Pyramid3D", "Pyramid3D.BuildChannel=windows")]
#endif
