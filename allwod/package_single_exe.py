"""Build one offline, self-contained Windows x64 EXE with installed .NET tools."""
from pathlib import Path
import hashlib
import json
import os
import shutil
import subprocess
import tempfile


ROOT = Path(__file__).resolve().parent
DOTNET = Path(os.environ.get("ProgramFiles", "C:/Program Files")) / "dotnet"
SDK = sorted((DOTNET / "sdk").glob("10.*"), key=lambda p: tuple(map(int, p.name.split("."))))[-1]
PACK_NAMES = [
    "Microsoft.NETCore.App.Host.win-x64",
    "Microsoft.NETCore.App.Ref",
    "Microsoft.WindowsDesktop.App.Ref",
]
version_sets = [{p.name for p in (DOTNET / "packs" / name).iterdir()} for name in PACK_NAMES]
version_sets += [{p.name for p in (DOTNET / "shared" / name).iterdir()}
                 for name in ["Microsoft.NETCore.App", "Microsoft.WindowsDesktop.App"]]
VERSION = sorted(set.intersection(*version_sets), key=lambda v: tuple(map(int, v.split("."))))[-1]
if not VERSION.startswith("10."):
    raise RuntimeError("This offline single-file configuration requires matching .NET 10 tools and runtime.")

(ROOT / ".work").mkdir(exist_ok=True)
WORK = Path(tempfile.mkdtemp(prefix="single-exe-", dir=ROOT / ".work"))
STAGE = WORK / "payload"
STAGE.mkdir()
PUBLISH = WORK / "publish"
PUBLISH.mkdir()


def run(args, **kwargs):
    return subprocess.run([str(a) for a in args], check=True, **kwargs)


def compile_cs(name, sources, references, gui=False, extra=None):
    target = WORK / f"{name}.dll"
    args = ["/nologo", "/langversion:12", "/nullable:enable", "/optimize+",
            "/target:" + ("winexe" if gui else "exe"), "/out:" + str(target)]
    args += ["/reference:" + str(p) for p in references]
    args += extra or []
    args += [str(p) for p in sources]
    response = WORK / f"{name}.rsp"
    response.write_text("\n".join('"' + a + '"' for a in args), encoding="utf-8-sig")
    run([DOTNET / "dotnet.exe", SDK / "Roslyn/bincore/csc.dll", "@" + str(response)])
    return target


def config(path):
    path.write_text(json.dumps({"runtimeOptions": {
        "tfm": "net10.0", "rollForward": "Disable",
        "framework": {"name": "Microsoft.NETCore.App", "version": VERSION}
    }}), encoding="utf-8")


references = {}
for name in ["Microsoft.NETCore.App.Ref", "Microsoft.WindowsDesktop.App.Ref"]:
    for p in (DOTNET / "packs" / name / VERSION / "ref/net10.0").glob("*.dll"):
        references[p.name] = p
source_dir = WORK / "source"
source_dir.mkdir()
source_hashes = {}
for p in sorted((ROOT / "src").glob("*.cs")):
    source_hashes[p.name] = hashlib.sha256(p.read_bytes()).hexdigest()
    shutil.copyfile(p, source_dir / p.name)
framework_attribute = source_dir / "Framework.cs"
framework_attribute.write_text(
    'using System.Runtime.Versioning;\n[assembly: TargetFramework(".NETCoreApp,Version=v10.0", FrameworkDisplayName=".NET 10.0")]\n',
    encoding="utf-8")

application = compile_cs("allwod", sorted(source_dir.glob("*.cs")), references.values(), gui=True,
                         extra=["/win32icon:" + str(ROOT / "src/app.ico")])

# Verify the same data model against the runtime bundled in this executable.
checks = compile_cs("ModelChecks", [source_dir / "Loc.cs", source_dir / "Model.cs", source_dir / "MediaStore.cs", source_dir / "WodContainer.cs", source_dir / "GlobalUsings.cs",
                                    source_dir / "Translit.cs", source_dir / "TranslitData.cs",
                                    source_dir / "Japanese.cs", source_dir / "JapaneseData.cs", source_dir / "Recent.cs",
                                    source_dir / "TargetSearch.cs", ROOT / "tests/Program.cs"], references.values())
config(WORK / "ModelChecks.runtimeconfig.json")
checked = subprocess.run([DOTNET / "dotnet.exe", checks], capture_output=True, text=True, encoding="utf-8", errors="replace", cwd=ROOT, env={**os.environ,"TEMP":str(WORK),"TMP":str(WORK)})
print(checked.stdout, checked.stderr, flush=True)
checked.check_returncode()
if "29 checks passed." not in checked.stdout:
    raise RuntimeError("The data checks did not complete.")

key = ".NETCoreApp,Version=v10.0/win-x64"
deps = {"runtimeTarget": {"name": key, "signature": ""}, "compilationOptions": {}, "targets": {key: {}}, "libraries": {}}
for name in ["Microsoft.NETCore.App", "Microsoft.WindowsDesktop.App"]:
    folder = DOTNET / "shared" / name / VERSION
    data = json.loads((folder / (name + ".deps.json")).read_text(encoding="utf-8-sig"))
    deps["targets"][key].update(data["targets"][key])
    deps["libraries"].update(data["libraries"])
    for p in folder.rglob("*"):
        if not p.is_file() or p.suffix.lower() in {".json", ".pdb", ".xml"}:
            continue
        target = STAGE / p.relative_to(folder)
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(p, target)
shutil.copyfile(application, STAGE / "allwod.dll")
deps["targets"][key]["allwod/1.0.0"] = {
    "dependencies": {"Microsoft.NETCore.App.Runtime.win-x64": VERSION, "Microsoft.WindowsDesktop.App.Runtime.win-x64": VERSION},
    "runtime": {"allwod.dll": {}}
}
deps["libraries"]["allwod/1.0.0"] = {"type": "project", "serviceable": False, "sha512": ""}
(STAGE / "allwod.deps.json").write_text(json.dumps(deps), encoding="utf-8")
(STAGE / "allwod.runtimeconfig.json").write_text(json.dumps({"runtimeOptions": {
    "tfm": "net10.0", "includedFrameworks": [
        {"name": "Microsoft.NETCore.App", "version": VERSION},
        {"name": "Microsoft.WindowsDesktop.App", "version": VERSION}],
    "configProperties": {"System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization": False}
}}), encoding="utf-8")

for name in ["LICENSE.txt", "ThirdPartyNotices.txt"]:
    shutil.copyfile(DOTNET / name, STAGE / name)

helper = WORK / "Package.cs"
helper.write_text(r'''using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.NET.HostModel.AppHost;
using Microsoft.NET.HostModel.Bundle;
class Package {
 static void Main(string[] a) {
  var stage=a[0]; var publish=a[1]; var template=a[2];
  HostWriter.CreateAppHost(template,Path.Combine(stage,"allwod.exe"),"allwod.dll",true,Path.Combine(stage,"allwod.dll"),false,false,null);
  var files=Directory.GetFiles(stage,"*",SearchOption.AllDirectories).Select(p=>new FileSpec(p,Path.GetRelativePath(stage,p))).ToList();
  var bundler=new Bundler("allwod.exe",publish,BundleOptions.BundleAllContent|BundleOptions.EnableCompression,OSPlatform.Windows,Architecture.X64,new Version(10,0),false,"allwod",false);
  Console.WriteLine(bundler.GenerateBundle(files));
 }
}''', encoding="utf-8")
host_model = SDK / "Microsoft.NET.HostModel.dll"
helper_dll = compile_cs("Package", [helper], list(references.values()) + [host_model])
config(WORK / "Package.runtimeconfig.json")
shutil.copyfile(host_model, WORK / host_model.name)
template = DOTNET / "packs/Microsoft.NETCore.App.Host.win-x64" / VERSION / "runtimes/win-x64/native/singlefilehost.exe"
run([DOTNET / "dotnet.exe", helper_dll, STAGE, PUBLISH, template])

# Suppress installer prompts during automated verification and disallow global runtimes.
verify_environment = os.environ.copy()
verify_environment.update({"DOTNET_ROOT": str(WORK / "no-global-runtime"),
                           "DOTNET_ROOT_X64": str(WORK / "no-global-runtime"),
                           "DOTNET_MULTILEVEL_LOOKUP": "0", "DOTNET_DISABLE_GUI_ERRORS": "1",
                           "DOTNET_BUNDLE_EXTRACT_BASE_DIR": str(WORK / "runtime-check")})
verification = run([PUBLISH / "allwod.exe", "--verify-runtime"], capture_output=True, timeout=45, env=verify_environment)
result = json.loads(verification.stdout)
if result["runtime"] != VERSION or result["instances"] != 28:
    raise RuntimeError("The standalone runtime or example data check failed.")
for name, expected in source_hashes.items():
    if hashlib.sha256((ROOT / "src" / name).read_bytes()).hexdigest() != expected:
        raise RuntimeError("The source changed during packaging; the executable has not been delivered.")

destination = ROOT.parent / "allwod-map.exe"
shutil.copyfile(PUBLISH / "allwod.exe", destination)
info = {"executable": str(destination), "runtime": VERSION, "architecture": "win-x64", "selfContained": True,
        "singleFile": True, "sourceProjectTarget": "net8.0-windows", "packagedTarget": "net10.0-windows",
        "dataChecks": 29, "exampleInstances": 28, "sourceHashes": source_hashes,
        "sha256": hashlib.sha256(destination.read_bytes()).hexdigest()}
(ROOT / "single-exe-build-info.json").write_text(json.dumps(info, ensure_ascii=False, indent=2), encoding="utf-8")
print("SINGLE_EXE_VERIFIED=" + json.dumps(info, ensure_ascii=False), flush=True)
