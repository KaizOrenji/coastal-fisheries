using System.Runtime.CompilerServices;
using System.Runtime.Loader;
if (args.Length != 4) throw new ArgumentException("Verification <official runtime> <stock Kenshi> <candidate> <new output dir>");
string runtime=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(context,name)=>{string file=Path.Combine(runtime,name.Name+".dll");return File.Exists(file)?context.LoadFromAssemblyPath(file):null;};
return Run(args[1..]);
[MethodImpl(MethodImplOptions.NoInlining)] static int Run(string[] args){Integration.Run(args[0],args[1],args[2]);return 0;}
