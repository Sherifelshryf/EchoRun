"""Offline compile check for Echo Run scripts.

Compiles Assets/Scripts with the .NET SDK against the Unity reference assemblies listed in the
Unity-generated Assembly-CSharp*.csproj files. It works while the Unity Editor is open.

This catches C# syntax, type and API-signature errors. It does NOT replace a Unity compile:
it skips Unity's source generators/IL post-processing, and the "player" pass only approximates
a device build (it drops UNITY_EDITOR defines and editor assemblies).

Usage: python Tools/compile_check.py
"""
import os
import re
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET
from xml.sax.saxutils import escape

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPTS = os.path.join(ROOT, "Assets", "Scripts")
TESTS = os.path.join(ROOT, "Assets", "Tests")
WORK = os.path.join(ROOT, "Temp", "EchoRunCompileCheck")


def read_csproj(name):
    path = os.path.join(ROOT, name)
    if not os.path.exists(path):
        sys.exit(f"{name} not found. Open the project in Unity once so it generates the project files.")
    tree = ET.parse(path)
    defines = ""
    refs = {}
    for el in tree.iter():
        tag = el.tag.split("}")[-1]
        if tag == "DefineConstants" and el.text:
            defines = el.text
        elif tag == "Reference":
            hint = next((c.text for c in el if c.tag.split("}")[-1] == "HintPath"), None)
            if hint:
                full = hint if os.path.isabs(hint) else os.path.join(ROOT, hint)
                refs[el.get("Include")] = full
    return defines, refs


def sources(editor):
    found = []
    for folder, _, files in os.walk(SCRIPTS):
        is_editor = os.sep + "Editor" in folder[len(SCRIPTS):]
        if is_editor == editor:
            found += [os.path.join(folder, f) for f in files if f.endswith(".cs")]
    return sorted(found)


def test_sources():
    return sorted(os.path.join(folder, f) for folder, _, files in os.walk(TESTS) for f in files if f.endswith(".cs"))


def is_editor_ref(name):
    return name.startswith("UnityEditor") or ".Editor" in name or "TestRunner" in name or name == "nunit.framework"


def build(label, assembly, files, defines, refs):
    out = os.path.join(WORK, label)
    shutil.rmtree(out, ignore_errors=True)
    os.makedirs(out)
    compile_items = "\n".join(f'    <Compile Include="{escape(f)}" />' for f in files)
    ref_items = "\n".join(
        f'    <Reference Include="{escape(n)}"><HintPath>{escape(p)}</HintPath><Private>false</Private></Reference>'
        for n, p in sorted(refs.items()))
    project = f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <AssemblyName>{assembly}</AssemblyName>
    <EnableDefaultItems>false</EnableDefaultItems>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
    <NoStdLib>true</NoStdLib>
    <NoConfig>true</NoConfig>
    <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
    <OutputPath>bin\\</OutputPath>
    <NoWarn>0169;0649;MSB3277</NoWarn>
    <DefineConstants>{escape(defines)}</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
{compile_items}
{ref_items}
  </ItemGroup>
</Project>
"""
    csproj = os.path.join(out, assembly + ".csproj")
    with open(csproj, "w", encoding="utf-8") as fh:
        fh.write(project)
    result = subprocess.run(["dotnet", "build", csproj, "-nologo", "-v", "q", "-clp:NoSummary"],
                            capture_output=True, text=True)
    diagnostics = sorted({line.strip() for line in result.stdout.splitlines()
                          if re.search(r"(error|warning) [A-Z]+\d+", line)})
    status = "OK" if result.returncode == 0 else "FAILED"
    print(f"[{status}] {label}: {len(files)} files")
    for line in diagnostics:
        print("   " + line.replace(ROOT + os.sep, ""))
    if result.returncode != 0 and not diagnostics:
        print(result.stdout[-3000:], result.stderr[-3000:])
    return result.returncode == 0, os.path.join(out, "bin", assembly + ".dll")


def main():
    runtime_defines, runtime_refs = read_csproj("Assembly-CSharp.csproj")
    editor_defines, editor_refs = read_csproj("Assembly-CSharp-Editor.csproj")
    runtime_files, editor_files = sources(False), sources(True)

    ok_editor_runtime, runtime_dll = build("runtime (editor defines)", "EchoRun", runtime_files, runtime_defines, runtime_refs)

    player_defines = ";".join(d for d in runtime_defines.split(";") if not d.startswith("UNITY_EDITOR"))
    player_refs = {n: p for n, p in runtime_refs.items() if not is_editor_ref(n)}
    ok_player, _ = build("runtime (player approximation)", "EchoRunPlayer", runtime_files, player_defines, player_refs)

    ok_editor = True
    if editor_files:
        if ok_editor_runtime:
            refs = dict(editor_refs)
            refs["EchoRun"] = runtime_dll
            ok_editor, _ = build("editor", "EchoRun.Editor", editor_files, editor_defines, refs)
        else:
            print("[SKIPPED] editor: runtime assembly failed")
            ok_editor = False

    ok_tests = True
    tests = test_sources()
    if tests and ok_editor_runtime:
        refs = dict(editor_refs)
        refs["EchoRun"] = runtime_dll
        # Test-only package assemblies that the generated csproj files don't reference.
        for name in ["Unity.InputSystem.TestFramework"]:
            dll = os.path.join(ROOT, "Library", "ScriptAssemblies", name + ".dll")
            if os.path.exists(dll):
                refs[name] = dll
        ok_tests, _ = build("tests", "EchoRun.Tests", tests, editor_defines, refs)

    sys.exit(0 if ok_editor_runtime and ok_player and ok_editor and ok_tests else 1)


if __name__ == "__main__":
    main()
