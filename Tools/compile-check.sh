#!/bin/bash
# THE COMPILE GATE. Run this before every push.
#
# A missing enum member or a wrong signature used to cost a twenty-minute CI run to discover, and it happened
# twice in one evening: HumanBodyBones has Chest and UpperChest, not Spine1 and Spine2, and nothing local said so.
# This compiles the viewmodel scripts with the same Roslyn and against the same reference assemblies the editor
# compiles them with, so that class of mistake is caught in two seconds instead of a run.
#
# It checks that the code COMPILES and nothing else. It does not run Unity, does not open the scene, and does not
# replace the smoke test or the frames.
#
#   UNITY_MANAGED=/path/to/Unity/Editor/Data/Managed Tools/compile-check.sh
#
# UNITY_MANAGED is the editor's Managed folder (it holds UnityEngine/*.dll and UnityEditor.dll). The compiler is
# the .NET SDK's Roslyn; set DOTNET_CSC if it is somewhere else.
set -u
cd "$(dirname "$0")/.." || exit 3

MANAGED=${UNITY_MANAGED:-/tmp/unity/Editor/Data/Managed}
NETSTD=${UNITY_NETSTANDARD:-/tmp/unity/Editor/Data/NetStandard/ref/2.1.0/netstandard.dll}
DOTNET=${DOTNET:-$HOME/.dotnet/dotnet}
CSC=${DOTNET_CSC:-$(ls "$HOME"/.dotnet/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | head -1)}

if [ ! -d "$MANAGED/UnityEngine" ] || [ ! -f "$NETSTD" ] || [ ! -x "$DOTNET" ] || [ -z "$CSC" ]; then
  echo "compile-check: no Unity reference assemblies or no Roslyn compiler; nothing was checked"
  echo "compile-check: set UNITY_MANAGED, UNITY_NETSTANDARD and DOTNET_CSC"
  exit 3
fi

REFS="-r:$NETSTD -r:$MANAGED/UnityEditor.dll"
for f in "$MANAGED"/UnityEngine/*.dll; do REFS="$REFS -r:$f"; done

SRC=$(ls Assets/FPArmsTest/*.cs Assets/FPArmsTest/Editor/*.cs \
        Assets/Editor/ArmMeshSplit.cs Assets/Editor/TextureReadable.cs Assets/Editor/CivilianImport.cs 2>/dev/null)
[ -z "$SRC" ] && { echo "compile-check: no sources found"; exit 3; }

OUT=$(mktemp -d)/compile-check.dll
"$DOTNET" "$CSC" -nologo -noconfig -nostdlib+ -target:library -langversion:latest \
  -define:UNITY_EDITOR -define:UNITY_EDITOR_LINUX -define:UNITY_6000_3_OR_NEWER -define:UNITY_STANDALONE \
  $REFS -out:"$OUT" $SRC 2>&1 | tee /tmp/compile-check.log | grep -E "error CS" 
ERRORS=$(grep -c "error CS" /tmp/compile-check.log)
if [ "$ERRORS" -gt 0 ]; then
  echo "compile-check: FAILED with $ERRORS error(s) - do not push"
  exit 1
fi
echo "compile-check: OK - the viewmodel scripts compile against the Unity reference assemblies"
