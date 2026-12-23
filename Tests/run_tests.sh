#!/usr/bin/env bash
# Kompiliert die Unity-unabhängigen Teile (Core, Mock-Engine, Datenmodelle) mit den Tests
# und führt sie aus. Braucht mono (Paket mono-mcs bzw. mono-complete).
set -euo pipefail
cd "$(dirname "$0")/.."

SCRIPTS=Assets/NotfallSIM/Scripts
OUT=$(mktemp -d)
trap 'rm -rf "$OUT"' EXIT

mcs -nologo -warnaserror- \
    -r:System.Runtime.Serialization.dll \
    -out:"$OUT/tests.exe" \
    $SCRIPTS/Core/*.cs \
    $SCRIPTS/Data/DataModels.cs \
    $SCRIPTS/Data/CaseTexts.cs \
    $SCRIPTS/Data/ScenarioGenerator.cs \
    $SCRIPTS/Data/Examination.cs \
    $SCRIPTS/Data/DiagnosisEvaluation.cs \
    $SCRIPTS/Data/Coach.cs \
    $SCRIPTS/Data/Triage.cs \
    $SCRIPTS/Data/Rescue.cs \
    $SCRIPTS/Engines/MockPhysiologyEngine.cs \
    $SCRIPTS/Crash/Biomechanics.cs \
    $SCRIPTS/Anatomy/AnatomyFile.cs \
    $SCRIPTS/Anatomy/AnatomyInjuryMap.cs \
    $SCRIPTS/Anatomy/TissueDatabase.cs \
    $SCRIPTS/Anatomy/SkinMarks.cs \
    $SCRIPTS/Anatomy/SkinPerfusion.cs \
    $SCRIPTS/Anatomy/BloodFlow.cs \
    $SCRIPTS/Anatomy/CrashMarks.cs \
    $SCRIPTS/Anatomy/SkinDamage.cs \
    $SCRIPTS/Anatomy/SkinCurvature.cs \
    $SCRIPTS/Anatomy/BoneFracture.cs \
    $SCRIPTS/Anatomy/StabChannel.cs \
    $SCRIPTS/Anatomy/WoundSite.cs \
    $SCRIPTS/Anatomy/SkinCut.cs \
    $SCRIPTS/Anatomy/TissueColumn.cs \
    $SCRIPTS/Anatomy/SkinTear.cs \
    $SCRIPTS/Anatomy/SkinRefine.cs \
    $SCRIPTS/Anatomy/OpenWounds.cs \
    $SCRIPTS/Anatomy/StumpBuilder.cs \
    $SCRIPTS/Anatomy/BloodStains.cs \
    $SCRIPTS/Anatomy/EyeSigns.cs \
    $SCRIPTS/Anatomy/Incisions.cs \
    $SCRIPTS/Crash/InjuryRisk.cs \
    $SCRIPTS/Crash/OrganMechanics.cs \
    $SCRIPTS/Crash/MuscleTone.cs \
    $SCRIPTS/Crash/ImpactModel.cs \
    $SCRIPTS/Crash/AirbagGas.cs \
    $SCRIPTS/Crash/TrafficSim.cs \
    $SCRIPTS/Crash/VehicleShape.cs \
    $SCRIPTS/Crash/MotorcycleSim.cs \
    $SCRIPTS/Crash/FractureSpecs.cs \
    $SCRIPTS/Crash/SoftBody.cs \
    $SCRIPTS/Crash/JointStops.cs \
    $SCRIPTS/Crash/JointRange.cs \
    $SCRIPTS/Crash/SoftImpact.cs \
    $SCRIPTS/Crash/MeshPick.cs \
    $SCRIPTS/Crash/Ligaments.cs \
    $SCRIPTS/Crash/SegmentInertia.cs \
    $SCRIPTS/Crash/BoneModel.cs \
    $SCRIPTS/Crash/ThoraxModel.cs \
    Tests/NotfallSimTests.cs

mono "$OUT/tests.exe" Assets/StreamingAssets/NotfallSIM
