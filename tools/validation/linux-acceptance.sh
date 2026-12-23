#!/usr/bin/env bash
set -euo pipefail

label=${1:?validation label required}
phase=${2:?phase required: prepare, consumer, otv, awt, nmt, bmt, bmt-publish, shared, workflow, awt-dialogue, awt-archive, neutral-scenes, neutral-consumer}
case "$label" in *[!A-Za-z0-9_-]*|'') echo 'Invalid validation label' >&2; exit 2;; esac
host_root="$(cd -- "$(dirname -- "$0")/../.." && pwd)"
cache_root=${MULTITOOL_ACCEPTANCE_CACHE_ROOT:-$HOME/.cache/multitool-modernization-20260909}
validation_root="$cache_root/$label"
host_evidence="$host_root/TestOutput/linux-acceptance/$label"
export DOTNET_ROOT="$cache_root/dotnet"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export DOTNET_gcServer=0 DOTNET_GCConserveMemory=5 MSBUILDDISABLENODEREUSE=1

# Corpus roots. Override with MULTITOOL_CORPUS_ROOT when the repositories live elsewhere.
# Repositories were relocated to C:/dev/Multitool on 2026-09-11; BethesdaMultitool and
# AweMultitool were formerly named Xbox360MemoryCarver and JimmyPCTool.
corpus_repo_root=${MULTITOOL_CORPUS_ROOT:-/mnt/c/dev/Multitool}
corpus_repo_dir() {
    case "$1" in
    otv) printf '%s\n' OTWINRe;;
    awt) printf '%s\n' AweMultitool;;
    nmt) printf '%s\n' NeversoftMultitool;;
    bmt) printf '%s\n' BethesdaMultitool;;
    *) return 2;;
    esac
}
corpus_sample_path() { printf '%s/%s/Sample\n' "$corpus_repo_root" "$(corpus_repo_dir "$1")"; }

if [ "$phase" = prepare ]; then
    if [ -e "$validation_root" ]; then echo 'Validation destination already exists' >&2; exit 2; fi
    mkdir -p "$validation_root/evidence"
    python3 - "$host_evidence" <<'PYARCHIVE'
import hashlib,json,sys,tarfile
from pathlib import Path,PurePosixPath
root=Path(sys.argv[1]); manifest=json.loads((root/'source-manifest.json').read_text())
with (root/'source.tar').open('rb', buffering=0) as stream:
    # Keep individual DrvFs reads small under a constrained validation VM.
    # A 256 KiB readinto failed with ENOMEM despite available reclaimable memory.
    digest=hashlib.sha256()
    for chunk in iter(lambda: stream.read(8192), b''):
        digest.update(chunk)
    assert digest.hexdigest()==manifest['archiveSha256'],'Archive bytes changed'
with tarfile.open(root/'source.tar') as archive:
    names=set()
    for item in archive:
        name=item.name
        assert item.isfile() and not PurePosixPath(name).is_absolute() and '\\' not in name and ':' not in name,name
        assert all(part not in {'','.','..'} for part in name.split('/')),name
        assert name not in names, name
        names.add(name)
PYARCHIVE
    tar -xf "$host_evidence/source.tar" -C "$validation_root"
    cp "$host_evidence/source-manifest.json" "$validation_root/source-manifest.json"
    python3 - "$validation_root" <<'PY'
import hashlib,json,sys
from pathlib import Path
root=Path(sys.argv[1]); manifest=json.loads((root/'source-manifest.json').read_text())
for label,source in manifest['sources'].items():
    for entry in source['files']:
        assert hashlib.sha256((root/label/entry['path']).read_bytes()).hexdigest()==entry['sha256'],entry['path']
for entry in manifest['packages']:
    assert hashlib.sha256((root/'packages'/entry['path']).read_bytes()).hexdigest()==entry['sha256'],entry['path']
print('Extracted sources and packages match manifest hashes.')
PY
    dependency_mode=$(python3 -c 'import json,sys;print(json.load(open(sys.argv[1])).get("dependencyMode","historical-packages"))' "$validation_root/source-manifest.json")
    if [ "$dependency_mode" = source-only ]; then
        python3 "$validation_root/validation/verify-source-snapshot.py" --root "$validation_root" --prepare \
            | tee "$validation_root/evidence/source-only-prepare.json"
    elif [ "$dependency_mode" = historical-packages ]; then
    for _app in otv awt nmt bmt; do
        if [ -d "$validation_root/$_app" ]; then
            _src=$(corpus_sample_path "$_app")
            if [ ! -d "$_src" ]; then
                echo "Missing corpus for $_app: $_src" >&2
                echo "Set MULTITOOL_CORPUS_ROOT if the repositories live elsewhere." >&2
                exit 2
            fi
            ln -s "$_src" "$validation_root/$_app/Sample"
        fi
    done
    cat > "$validation_root/NuGet.Config" <<XML
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /><add key="local" value="$validation_root/packages" /><add key="nuget" value="https://api.nuget.org/v3/index.json" /></packageSources>
  <packageSourceMapping><packageSource key="local"><package pattern="Slfx77.Multitool.*" /></packageSource><packageSource key="nuget"><package pattern="*" /></packageSource></packageSourceMapping>
</configuration>
XML
    else
        echo 'Unknown dependency mode' >&2; exit 2
    fi
    { date -u --iso-8601=seconds; uname -a; dotnet --info; } > "$validation_root/evidence/environment.log"
    cp "$validation_root/evidence/environment.log" "$host_evidence/"
    exit 0
fi

cd "$validation_root"
test -f source-manifest.json
mkdir -p "$host_evidence"
trap 'result=$?; cp evidence/* "$host_evidence/"; exit "$result"' EXIT
build=(-c Release -m:2 -nodeReuse:false -p:UseSharedCompilation=false "-p:RestoreConfigFile=$validation_root/NuGet.Config")
restore_parallel=(-m:2 -nodeReuse:false)
dependency_mode=$(python3 -c 'import json;print(json.load(open("source-manifest.json")).get("dependencyMode","historical-packages"))')
source_restore=()
required_projects=()
# Shared projects are single-target. Forcing TargetFrameworks on them prevents
# xUnit's single-target props from disabling MTP's duplicate generated entrypoint.
if [ "$dependency_mode" = source-only ]; then
    case "$phase" in consumer|neutral-consumer) echo 'Package-only consumers are historical compatibility gates, unavailable in source-only mode.' >&2; exit 2;; esac
    restore_parallel=(-m:1 -nodeReuse:false)
    build=(-c Release "${restore_parallel[@]}" -p:UseSharedCompilation=false -p:BuildInParallel=false
        -p:AnalyzerProfile=Full "-p:RestoreConfigFile=$validation_root/NuGet.Config"
        --no-restore -p:EnableWindowsTargeting=true)
    if [ "$phase" = bmt ] || [ "$phase" = bmt-publish ]; then build+=(-p:BuildTestsOnly=true); fi
    source_restore+=(-p:AnalyzerProfile=Full -p:UseSharedCompilation=false -p:BuildInParallel=false -p:RestoreAdditionalProjectSources=)
    python3 validation/verify-source-snapshot.py --root "$validation_root" | tee "evidence/source-only-$phase-before.json"
    compiler_serial=$(python3 - <<'PY'
import json
from pathlib import Path
manifest=json.loads(Path('source-manifest.json').read_text())
for label,source in manifest['sources'].items():
    name=('' if label=='shared' else 'shared/Multitool.Shared/')+'build/compiler-serial.rsp'
    if any(entry['path']==name for entry in source['files']):
        print((Path(label)/name).resolve());break
else:
    raise ValueError('Captured source lacks the maintained serial compiler policy.')
PY
)
    build+=("-p:CompilerResponseFile=$compiler_serial")
    # Source archives have no Git metadata. Use the same per-project revision
    # target as Windows. Older archives did not capture this helper.
    stamp_app=""
    case "$phase" in
        otv|awt|nmt|bmt) stamp_app=$phase;;
        awt-dialogue|awt-archive) stamp_app=awt;;
        bmt-publish) stamp_app=bmt;;
        workflow) stamp_app=nmt;;
    esac
    if [[ -n "$stamp_app" && -f validation/ArchiveRevisions.targets ]]; then
        python3 validation/verify-source-snapshot.py --root "$validation_root" --archive-properties "$stamp_app" \
            > "evidence/$phase-archive-properties.log"
        mapfile -t stamp < "evidence/$phase-archive-properties.log"
        build+=("${stamp[@]}")
    fi
    corpus_inputs=()
    case "$phase" in
    awt|awt-dialogue|awt-archive) corpus_inputs+=(awt);;
    nmt) corpus_inputs+=(nmt);;
    neutral-scenes) corpus_inputs+=(awt nmt);;
    otv) corpus_inputs+=(otv);;
    esac
    for application in "${corpus_inputs[@]}"; do
        python3 validation/verify-source-snapshot.py --root "$validation_root" --external "$application" \
            | tee "evidence/source-input-$application.log"
    done
    if [ "$phase" = otv ]; then
        python3 validation/verify-source-snapshot.py --root "$validation_root" --external otv-dls --fixture \
            | tee evidence/source-input-otv-dls.log
    fi
elif [ "$dependency_mode" != historical-packages ]; then
    echo 'Unknown dependency mode' >&2; exit 2
elif [ "$phase" = bmt ] || [ "$phase" = bmt-publish ]; then
    build+=(-p:BuildTestsOnly=true -p:EnableWindowsTargeting=true)
elif [ "$phase" = awt-archive ] || [ "$phase" = neutral-scenes ]; then
    build+=(-p:EnableWindowsTargeting=true)
elif [ "$phase" != shared ] && [ "$phase" != otv ]; then
    build+=(-p:TargetFrameworks=net10.0)
fi
if [ "$dependency_mode" = source-only ]; then
    # Exact third-party package versions can be reused across source checkpoints.
    export NUGET_PACKAGES="$cache_root/nuget-source"
else
    # Historical local Shared packages require an isolated cache for their payload checks.
    export NUGET_PACKAGES="$validation_root/nuget-apps"
fi

# Source builds restore the complete committed app graph before selecting net10.0
# for compilation. Never pass app TargetFrameworks overrides into the MTP tests.
if [ "$dependency_mode" = source-only ]; then
    case "$phase" in
    shared)
        for family in Core Media DevTools; do
            project="shared/tests/Slfx77.Multitool.$family.Tests/Slfx77.Multitool.$family.Tests.csproj"
            dotnet restore "${source_restore[@]}" "$project" --locked-mode --configfile "$validation_root/NuGet.Config" \
                -p:Configuration=Release "${restore_parallel[@]}" \
                | tee "evidence/source-shared-$family-restore.log"
            required_projects+=(--project "$project")
        done
        ;;
    awt|awt-dialogue|nmt|workflow)
        application=awt; project=AweMultitool
        if [ "$phase" = nmt ] || [ "$phase" = workflow ]; then application=nmt; project=NeversoftMultitool; fi
        dotnet restore "${source_restore[@]}" "$application/tests/$project.Tests/$project.Tests.csproj" --locked-mode \
            --configfile "$validation_root/NuGet.Config" -p:EnableWindowsTargeting=true \
            -p:Configuration=Release "${restore_parallel[@]}" | tee "evidence/source-$phase-restore.log"
        required_projects+=(--project "$application/src/$project/$project.csproj" --project "$application/tests/$project.Tests/$project.Tests.csproj")
        ;;
    otv) required_projects+=(--project otv/src/OregonTrailViewer/OregonTrailViewer.csproj --project otv/tests/OregonTrailViewer.Tests/OregonTrailViewer.Tests.csproj);;
    bmt|bmt-publish) required_projects+=(--project bmt/src/BethesdaMultitool/BethesdaMultitool.csproj --project bmt/tests/BethesdaMultitool.Tests/BethesdaMultitool.Tests.csproj);;
    awt-archive) required_projects+=(--project awt/src/AweMultitool/AweMultitool.csproj --project awt/tests/AweMultitool.Tests/AweMultitool.Tests.csproj);;
    neutral-scenes)
        required_projects+=(--project shared/tests/Slfx77.Multitool.Media.Tests/Slfx77.Multitool.Media.Tests.csproj
            --project awt/src/AweMultitool/AweMultitool.csproj --project awt/tests/AweMultitool.Tests/AweMultitool.Tests.csproj
            --project nmt/src/NeversoftMultitool/NeversoftMultitool.csproj --project nmt/tests/NeversoftMultitool.Tests/NeversoftMultitool.Tests.csproj)
        ;;
    esac
fi

# The source-only route requires explicit inputs; historical labels retain their
# original corpus locations so their recorded acceptance behavior remains replayable.
corpus_root() {
    if [ "$dependency_mode" = source-only ]; then
        python3 validation/verify-source-snapshot.py --root "$validation_root" --external "$1"
    else
        case "$1" in
        otv|awt|nmt|bmt) corpus_sample_path "$1";;
        *) return 2;;
        esac
    fi
}

# Inspect the compressed assemblies in the executable itself. The preflight
# checks the archived verifier against its manifest before it can run here.
verify_published_revisions() {
    if [[ "$dependency_mode" != source-only || ! -s "evidence/$phase-archive-properties.log" ]]; then
        return 0
    fi
    if [[ ! -f validation/verify-linux-bundle.cs ]]; then
        echo "Historical archive without a bundle verifier. Check published revisions separately." >&2
        return 0
    fi
    dotnet run --file validation/verify-linux-bundle.cs -- "$1" "evidence/$phase-archive-properties.log" \
        | tee "evidence/$phase-bundle-versions.log"
}

# Validate the neutral public API with a fresh cache and no source project references.
run_neutral_consumer() {
    verify_neutral_consumer_lock() {
        python3 - <<'PYLOCK'
import hashlib,json
from pathlib import Path
manifest=json.loads(Path('source-manifest.json').read_text())
entry=next(x for x in manifest['sources']['consumer']['files'] if x['path']=='packages.lock.json')
actual=hashlib.sha256(Path('consumer/packages.lock.json').read_bytes()).hexdigest()
assert actual==entry['sha256'],'Committed neutral consumer lock changed'
print(json.dumps({'CommittedLocksUnchanged':1,'Locks':{'consumer/packages.lock.json':actual}},indent=2))
PYLOCK
    }
    verify_neutral_consumer_lock | tee evidence/neutral-consumer-lock-before.json
    export NUGET_PACKAGES="$validation_root/nuget-neutral-consumer"
    test ! -e "$NUGET_PACKAGES"
    dotnet restore "${source_restore[@]}" consumer/NeutralSceneConsumer.csproj --locked-mode --configfile "$validation_root/NuGet.Config" \
        --no-cache | tee evidence/neutral-consumer-restore.log
    dotnet build consumer/NeutralSceneConsumer.csproj -c Release --no-restore \
        -m:2 -nodeReuse:false -p:UseSharedCompilation=false | tee evidence/neutral-consumer-build.log
    dotnet consumer/bin/Release/net10.0/NeutralSceneConsumer.dll | tee evidence/neutral-consumer-result.json
    python3 - <<'PY' | tee evidence/neutral-consumer-package-check.json
import hashlib,json,xml.etree.ElementTree as ET
from pathlib import Path
assets=json.loads(Path('consumer/obj/project.assets.json').read_text())
assert all(item['type']=='package' for item in assets['libraries'].values()),'Consumer has source project references'
references=ET.parse('consumer/NeutralSceneConsumer.csproj').findall('.//PackageReference')
assert not ET.parse('consumer/NeutralSceneConsumer.csproj').findall('.//ProjectReference')
for reference in references:
    key=reference.attrib['Include']+'/'+reference.attrib['Version']
    assert key in assets['libraries'],key
print(json.dumps({'SourceProjectReferences':0,'ExactPackages':[item.attrib for item in references]},indent=2))
PY
    verify_neutral_consumer_lock | tee evidence/neutral-consumer-lock-final.json
}

case "$phase" in
neutral-consumer)
    run_neutral_consumer
    ;;
neutral-scenes)
    verify_neutral_locks() {
        python3 - <<'PY'
import hashlib,json
from pathlib import Path
manifest=json.loads(Path('source-manifest.json').read_text());checked={}
for name in ['shared','awt','nmt']+(['consumer'] if 'consumer' in manifest['sources'] else []):
    source=manifest['sources'][name]
    for entry in source['files']:
        if Path(entry['path']).name!='packages.lock.json': continue
        path=Path(name)/entry['path']; actual=hashlib.sha256(path.read_bytes()).hexdigest()
        assert actual==entry['sha256'],f'Committed lock changed: {path}'
        checked[str(path)]=actual
assert len(checked)>=5,checked
print(json.dumps({'CommittedLocksUnchanged':len(checked),'Locks':checked},indent=2))
PY
    }
    verify_neutral_locks | tee evidence/neutral-locks-before.json
    dotnet restore "${source_restore[@]}" shared/tests/Slfx77.Multitool.Media.Tests/Slfx77.Multitool.Media.Tests.csproj \
        --locked-mode --configfile "$validation_root/NuGet.Config" -p:Configuration=Release \
        "${restore_parallel[@]}" | tee evidence/neutral-shared-restore.log
    dotnet test shared/tests/Slfx77.Multitool.Media.Tests/Slfx77.Multitool.Media.Tests.csproj \
        "${build[@]}" --no-restore | tee evidence/neutral-shared-tests.log
    for application in awt nmt; do
        project=AweMultitool
        if [ "$application" = nmt ]; then project=NeversoftMultitool; fi
        dotnet restore "${source_restore[@]}" "$application/tests/$project.Tests/$project.Tests.csproj" \
            --locked-mode --configfile "$validation_root/NuGet.Config" -p:EnableWindowsTargeting=true \
            -p:Configuration=Release "${restore_parallel[@]}" | tee "evidence/neutral-$application-restore.log"
        dotnet build "$application/tests/$project.Tests/$project.Tests.csproj" "${build[@]}" --no-restore \
            | tee "evidence/neutral-$application-build.log"
    done
    verify_neutral_locks | tee evidence/neutral-locks-after-build.json
    dotnet awt/tests/AweMultitool.Tests/bin/Release/net10.0/AweMultitool.Tests.dll \
        --filter-class '*Ase*' '*SkinnedExportTests' '*GltfExportCorpusTests' \
        '*Gr2ModelBuilderTests' '*GrnModelBuilderTests' '*Gr2AnimationReaderTests' '*GrnAnimationTests' \
        --explicit on --show-live-output on --no-ansi | tee evidence/neutral-awt-tests.log
    dotnet nmt/tests/NeversoftMultitool.Tests/bin/Release/net10.0/NeversoftMultitool.Tests.dll \
        --filter-class '*ArchiveAssetBackendZipTests' '*DdmNeutralSceneAdapterTests' '*DdmGeometryWriterTextureVariantTests' '*DdmCommandTests' \
        '*DdmFileTests' '*GltfModelExporterTests' '*GltfAuthoredNormalTests' '*GltfSingularBindTests' \
        '*GltfSkinnedTopologyTests' '*ModelExportServiceSkinningTests' \
        --explicit on --show-live-output on --no-ansi | tee evidence/neutral-nmt-tests.log
    for application in awt nmt; do
        project=AweMultitool
        if [ "$application" = nmt ]; then project=NeversoftMultitool; fi
        dotnet publish "$application/src/$project/$project.csproj" "${build[@]}" --no-restore \
            -f net10.0 -r linux-x64 --self-contained true -o "$validation_root/publish/$application" \
            | tee "evidence/neutral-$application-publish.log"
    done
    python3 "$validation_root/validation/neutral-published-smoke.py" \
        --awt "$validation_root/publish/awt/AweMultitool" --nmt "$validation_root/publish/nmt/NeversoftMultitool" \
        --output "$validation_root/neutral-published" | tee evidence/neutral-published-summary.json
    if [ "$dependency_mode" = historical-packages ]; then
        run_neutral_consumer
    else
        printf '%s\n' 'Pinned source dependencies validated; package-consumer compatibility is a separate historical gate.' | tee evidence/neutral-source-dependencies.log
    fi
    verify_neutral_locks | tee evidence/neutral-locks-final.json
    ;;
awt-archive)
    verify_awt_committed_locks() {
        python3 - <<'PY'
import hashlib,json
from pathlib import Path
manifest=json.loads(Path('source-manifest.json').read_text());checked={}
for entry in manifest['sources']['awt']['files']:
    if Path(entry['path']).name!='packages.lock.json': continue
    path=Path('awt')/entry['path'];actual=hashlib.sha256(path.read_bytes()).hexdigest()
    assert actual==entry['sha256'],f'Committed lock changed: {path}'
    checked[str(path)]=actual
assert checked,'The source manifest contains no AWT package locks.'
print(json.dumps({'CommittedLocksUnchanged':len(checked),'Locks':checked},indent=2))
PY
    }
    verify_awt_committed_locks | tee evidence/awt-archive-locks-before.json
    dotnet restore "${source_restore[@]}" awt/tests/AweMultitool.Tests/AweMultitool.Tests.csproj \
        --locked-mode --configfile "$validation_root/NuGet.Config" -p:EnableWindowsTargeting=true \
        -p:Configuration=Release "${restore_parallel[@]}" | tee evidence/awt-archive-locked-restore.log
    verify_awt_committed_locks | tee evidence/awt-archive-locks-after-restore.json
    dotnet build awt/tests/AweMultitool.Tests "${build[@]}" --no-restore | tee evidence/awt-archive-build.log
    dotnet awt/tests/AweMultitool.Tests/bin/Release/net10.0/AweMultitool.Tests.dll \
        --filter-class '*CabinetBrowsingTests' '*CabinetCorpusTests' '*ExploreWorkspaceTests' \
        --explicit on --show-live-output on --no-ansi | tee evidence/awt-archive-tests.log
    dotnet publish awt/src/AweMultitool "${build[@]}" --no-restore -f net10.0 -r linux-x64 --self-contained true \
        -o "$validation_root/publish/awt" | tee evidence/awt-archive-publish.log
    verify_published_revisions "$validation_root/publish/awt/AweMultitool"
    python3 "$validation_root/validation/awt-archive-smoke.py" "$validation_root/publish/awt/AweMultitool" \
        "$validation_root/archive-smoke" --corpus "$validation_root/awt/Sample/Builds" | tee evidence/awt-archive-published-summary.json
    verify_awt_committed_locks | tee evidence/awt-archive-locks-after-publish.json
    ;;
bmt|bmt-publish)
    # Restore the committed complete framework/RID graph before selecting portable
    # compilation. Restoring with BuildTestsOnly would prune Windows lock groups.
    verify_bmt_committed_locks() {
        python3 - <<'PY'
import hashlib,json
from pathlib import Path
manifest=json.loads(Path('source-manifest.json').read_text());checked={}
for entry in manifest['sources']['bmt']['files']:
    if Path(entry['path']).name!='packages.lock.json': continue
    path=Path('bmt')/entry['path'];actual=hashlib.sha256(path.read_bytes()).hexdigest()
    assert actual==entry['sha256'],f'Committed lock changed: {path}'
    checked[str(path)]=actual
assert checked,'The source manifest contains no BMT package locks.'
print(json.dumps({'CommittedLocksUnchanged':len(checked),'Locks':checked},indent=2))
PY
    }
    verify_bmt_committed_locks | tee evidence/bmt-locks-before.json
    dotnet restore "${source_restore[@]}" bmt/tests/BethesdaMultitool.Tests/BethesdaMultitool.Tests.csproj \
        --locked-mode --configfile "$validation_root/NuGet.Config" -p:EnableWindowsTargeting=true \
        -p:Configuration=Release "${restore_parallel[@]}" | tee evidence/bmt-locked-restore.log
    verify_bmt_committed_locks | tee evidence/bmt-locks-after-restore.json
    if [ "$phase" = bmt ]; then
        dotnet build bmt/tests/BethesdaMultitool.Tests "${build[@]}" --no-restore | tee evidence/bmt-build.log
        dotnet bmt/tests/BethesdaMultitool.Tests/bin/Release/net10.0/BethesdaMultitool.Tests.dll \
            --filter-class '*ExploreSourcePlannerTests' --filter-class '*BethesdaBrowseSourceTests' \
            --filter-class '*AssetNodeTests' --filter-class '*AssetTreeBuilderTests' \
            --filter-class '*AssetExportServiceTests' --filter-class '*SpriteDecodeBytesTests' \
            --filter-class '*ThumbnailCacheTests' --filter-class '*ActorInspectorTests' \
            --filter-class '*DialogueAudioIndexTests' --filter-class '*DialoguePluginIdentityTests' \
            --filter-class '*DialogueViewReaderTests' --filter-class '*LipDecoderTests' \
            --filter-class '*ActorInventoryGenerationTests' --filter-class '*NpcGeneratedInventoryEquipmentTests' \
            --filter-class '*NpcEquipmentResolverTests' --filter-class '*NpcWeaponLeveledListResolverTests' \
            --filter-class '*NpcBrowserDmpActorListTests' --filter-class '*TriReaderTests' --filter-class '*TriGeometryBindingTests' \
            --filter-class '*CreatureAssetPathTests' --filter-class '*EgmReaderTests' --filter-class '*EgmShapeDomainTests' \
            --filter-not-trait 'Category=BucketB' \
            --no-ansi | tee evidence/bmt-tests.log
    fi
    dotnet publish bmt/src/BethesdaMultitool "${build[@]}" --no-restore -f net10.0 -r linux-x64 --self-contained true \
        -p:PublishSingleFile=true -o "$validation_root/publish/bmt" | tee evidence/bmt-publish.log
    verify_published_revisions "$validation_root/publish/bmt/BethesdaMultitool"
    python3 "$validation_root/validation/bmt-published-smoke.py" \
        "$validation_root/publish/bmt/BethesdaMultitool" "$validation_root/bmt-smoke" \
        | tee evidence/bmt-published-summary.json
    python3 "$validation_root/validation/actor-published-smoke.py" \
        "$validation_root/publish/bmt/BethesdaMultitool" "$validation_root/actor-smoke" \
        | tee evidence/actor-published-summary.json
    python3 "$validation_root/validation/tri-published-smoke.py" \
        --binary "$validation_root/publish/bmt/BethesdaMultitool" --output "$validation_root/tri-smoke" \
        | tee evidence/tri-published-summary.json
    python3 - <<'PY'
import json,shutil
from pathlib import Path
summary=json.loads(Path('evidence/tri-published-summary.json').read_text())
shutil.copyfile(summary['report'],'evidence/tri-published-report.json')
PY
    verify_bmt_committed_locks | tee evidence/bmt-locks-after-publish.json
    ;;
shared)
    for family in Core Media DevTools; do
        project="shared/tests/Slfx77.Multitool.$family.Tests"
        dotnet build "$project" "${build[@]}" | tee "evidence/shared-$family-build.log"
        dotnet "$project/bin/Release/net10.0/Slfx77.Multitool.$family.Tests.dll" | tee "evidence/shared-$family-tests.log"
    done
    ;;
workflow)
    dotnet build nmt/tests/NeversoftMultitool.Tests "${build[@]}" | tee evidence/nmt-workflow-build.log
    dotnet nmt/tests/NeversoftMultitool.Tests/bin/Release/net10.0/NeversoftMultitool.Tests.dll \
        --filter-class '*BlenderLocatorTests' --no-ansi | tee evidence/nmt-workflow-tests.log
    ;;
consumer)
    export NUGET_PACKAGES="$validation_root/nuget-consumer"
    if [ -e "$NUGET_PACKAGES" ]; then echo 'Consumer package cache already exists' >&2; exit 2; fi
    dotnet restore "${source_restore[@]}" consumer/PackageConsumer.csproj --locked-mode --configfile NuGet.Config --no-cache | tee evidence/consumer-restore.log
    dotnet build consumer/PackageConsumer.csproj -c Release --no-restore -m:2 -nodeReuse:false -p:UseSharedCompilation=false | tee evidence/consumer-build.log
    dotnet consumer/bin/Release/net10.0/PackageConsumer.dll "$validation_root/consumer-output" | tee evidence/consumer-result.json
    python3 - <<'PY' | tee evidence/consumer-package-check.json
import hashlib,json,xml.etree.ElementTree as ET
from pathlib import Path
assets=json.loads(Path('consumer/obj/project.assets.json').read_text())
assert all(item['type']=='package' for item in assets['libraries'].values()),'Project dependency found'
shared={name:item['type'] for name,item in assets['libraries'].items() if name.startswith('Slfx77.Multitool.')}
references=ET.parse('consumer/PackageConsumer.csproj').findall('.//PackageReference')
expected={item.attrib['Include']+'/'+item.attrib['Version'] for item in references}
assert set(shared)==expected,shared
assert not assets['project']['restore'].get('projectReferences'), 'Source project reference found'
manifest=json.loads(Path('source-manifest.json').read_text())
lock=next(item for item in manifest['sources']['consumer']['files'] if item['path']=='packages.lock.json')
assert hashlib.sha256(Path('consumer/packages.lock.json').read_bytes()).hexdigest()==lock['sha256'],'Consumer lock changed'
print(json.dumps({'PackageOnly':True,'CommittedLockUnchanged':True,'SharedPackages':shared,'PackageFolders':list(assets['packageFolders'])},indent=2))
PY
    cp consumer/packages.lock.json evidence/consumer-packages.lock.json
    ;;
otv)
    verify_otv_committed_locks() {
        python3 - <<'PYLOCKS'
import hashlib,json
from pathlib import Path
manifest=json.loads(Path('source-manifest.json').read_text());checked={}
expected={'src/OregonTrailViewer/packages.lock.json','tests/OregonTrailViewer.Tests/packages.lock.json'}
tool_lock='tools/otassetaudit/packages.lock.json'
if any(entry['path']==tool_lock for entry in manifest['sources']['otv']['files']):
    expected.add(tool_lock)
for entry in manifest['sources']['otv']['files']:
    if entry['path'] not in expected: continue
    path=Path('otv')/entry['path'];actual=hashlib.sha256(path.read_bytes()).hexdigest()
    assert actual==entry['sha256'],f'Committed lock changed: {path}'
    checked[str(path)]=actual
assert set(checked)=={'otv/'+path for path in expected},checked
print(json.dumps({'CommittedLocksUnchanged':len(checked),'Locks':checked},indent=2))
PYLOCKS
    }
    verify_otv_committed_locks | tee evidence/otv-locks-before.json
    # The app normally offers only its portable target on Linux. Source consumers
    # opt into the complete lock graph through EnableWindowsTargeting in the app;
    # a global TargetFrameworks override would also alter the shared projects.
    otv_frameworks=()
    if [ "$dependency_mode" = historical-packages ]; then
        otv_frameworks+=('-p:TargetFrameworks=net10.0%3Bnet10.0-windows10.0.19041.0')
    fi
    dotnet restore "${source_restore[@]}" otv/src/OregonTrailViewer/OregonTrailViewer.csproj --locked-mode \
        --configfile "$validation_root/NuGet.Config" -p:EnableWindowsTargeting=true \
        "${otv_frameworks[@]}" -p:Configuration=Release \
        "${restore_parallel[@]}" | tee evidence/otv-app-locked-restore.log
    otv_test_restore=(--no-dependencies)
    if [ "$dependency_mode" = source-only ]; then
        otv_test_restore=(-p:EnableWindowsTargeting=true)
    fi
    dotnet restore "${source_restore[@]}" otv/tests/OregonTrailViewer.Tests/OregonTrailViewer.Tests.csproj --locked-mode "${otv_test_restore[@]}" \
        --configfile "$validation_root/NuGet.Config" -p:Configuration=Release \
        "${restore_parallel[@]}" | tee evidence/otv-tests-locked-restore.log
    verify_otv_committed_locks | tee evidence/otv-locks-after-restore.json
    dotnet build otv/tests/OregonTrailViewer.Tests "${build[@]}" --no-restore | tee evidence/otv-build.log
    dotnet otv/tests/OregonTrailViewer.Tests/bin/Release/net10.0/OregonTrailViewer.Tests.dll | tee evidence/otv-tests.log
    dotnet publish otv/src/OregonTrailViewer "${build[@]}" --no-restore -f net10.0 -r linux-x64 --self-contained true -p:PublishSingleFile=true -o "$validation_root/publish/otv" | tee evidence/otv-publish.log
    verify_otv_committed_locks | tee evidence/otv-locks-after-publish.json
    binary="$validation_root/publish/otv/OregonTrailViewer"
    verify_published_revisions "$binary"
    corpus="$(corpus_root otv)/Oregon Trail CD/OTWIN32"
    if [ "$dependency_mode" = source-only ]; then
        dls=$(python3 validation/verify-source-snapshot.py --root "$validation_root" --external otv-dls --fixture)
    else
        dls=/mnt/c/Windows/System32/drivers/gm.dls
    fi
    "$binary" help > evidence/otv-help.log
    "$binary" capabilities --json > evidence/otv-capabilities.json
    "$binary" scan "$corpus/OREGON32.DLL" --json > evidence/otv-scan.json
    "$binary" convert "$corpus/OREGON32.DLL" -o "$validation_root/converted/otv-resources" --json > evidence/otv-convert.json
    "$binary" convert "$corpus/GRUELING.MID" --dls "$dls" -o "$validation_root/converted/otv-midi" --json > evidence/otv-midi.json
    python3 - "$validation_root" <<'PY' | tee evidence/otv-published-summary.json
import hashlib,json,sys,wave
from pathlib import Path
root=Path(sys.argv[1]); evidence=root/'evidence'
scan=json.loads((evidence/'otv-scan.json').read_text()); converted=json.loads((evidence/'otv-convert.json').read_text())
midi=json.loads((evidence/'otv-midi.json').read_text())
assert len(scan)==521,len(scan)
assert len(converted)==421 and all(item['Success'] for item in converted)
assert len(midi)==1 and midi[0]['Success'],midi
path=next((root/'converted/otv-midi').rglob('*.wav'))
with wave.open(str(path),'rb') as audio:
    pcm={'Channels':audio.getnchannels(),'SampleRate':audio.getframerate(),'Frames':audio.getnframes(),'SampleWidth':audio.getsampwidth()}
assert pcm=={'Channels':2,'SampleRate':44100,'Frames':2015998,'SampleWidth':2},pcm
binary=root/'publish/otv/OregonTrailViewer'
print(json.dumps({'Catalog':len(scan),'Converted':len(converted),'Failures':0,'MidiPcm':pcm,'BinarySha256':hashlib.sha256(binary.read_bytes()).hexdigest()},indent=2))
PY
    ;;
awt)
    dotnet build awt/tests/AweMultitool.Tests "${build[@]}" | tee evidence/awt-build.log
    dotnet awt/tests/AweMultitool.Tests/bin/Release/net10.0/AweMultitool.Tests.dll --progress off | tee evidence/awt-default-tests.log
    dotnet awt/tests/AweMultitool.Tests/bin/Release/net10.0/AweMultitool.Tests.dll --progress off --explicit on --filter-class '*SkinnedExportTests' '*GltfExportCorpusTests' '*Gr2ModelBuilderTests' '*GrnModelBuilderTests' '*Gr2AnimationReaderTests' '*GrnAnimationTests' '*ExploreWorkspaceTests' '*PreferencesCommandTests' '*LatestOnlyJobTests' | tee evidence/awt-focused-tests.log
    dotnet publish awt/src/AweMultitool "${build[@]}" -f net10.0 -r linux-x64 --self-contained true -o "$validation_root/publish/awt" | tee evidence/awt-publish.log
    binary="$validation_root/publish/awt/AweMultitool"
    verify_published_revisions "$binary"
    "$binary" --no-gui --help > evidence/awt-help.log
    "$binary" preferences --help > evidence/awt-preferences-help.log
    corpus="$(corpus_root awt)/Builds"
    mesh="$corpus/Jimmy Neutron Boy Genius (2001-10-2, PC - Final)/DATA1/omt/level1.omt"
    dialogue="$corpus/SpongeBob SquarePants Employee of the Month (2002-9-4, PC - Final)/DATA1/dialogue/c1l2s1.sb2"
    audio="$corpus/The SpongeBob SquarePants Movie (2004-9-3, PC - Final)/DATA1/Elements/Effects/EffectModels/anemone_click.sbv"
    "$binary" mesh "$mesh" --no-entities -o "$validation_root/converted/awt-mesh" > evidence/awt-published-mesh.log
    "$binary" canvas "$mesh" -o "$validation_root/converted/awt-canvas" > evidence/awt-published-canvas.log
    "$binary" script "$dialogue" --tsv "$validation_root/converted/awt-dialogue.tsv" --json "$validation_root/converted/awt-dialogue-json" > evidence/awt-published-dialogue.log
    "$binary" audio "$audio" -o "$validation_root/converted/awt-audio" > evidence/awt-published-audio.log
    python3 - "$validation_root" "$mesh" "$dialogue" "$audio" <<'PY' | tee evidence/awt-published-summary.json
import hashlib,json,struct,sys,wave
from pathlib import Path
root=Path(sys.argv[1]); outputs=root/'converted'
models=list((outputs/'awt-mesh').rglob('*.glb')); assert len(models)==1,models
data=models[0].read_bytes(); magic,version,size=struct.unpack_from('<III',data)
assert (magic,version,size)==(0x46546c67,2,len(data))
length,kind=struct.unpack_from('<II',data,12); assert kind==0x4e4f534a
model=json.loads(data[20:20+length]); assert len(model['meshes'])>0
pngs=list((outputs/'awt-canvas').rglob('*.png')); assert len(pngs)>0
assert all(path.read_bytes()[:8]==b'\x89PNG\r\n\x1a\n' for path in pngs)
dialogue=(outputs/'awt-dialogue.tsv').read_text(encoding='utf-8-sig').splitlines(); assert len(dialogue)>1
json_outputs=list((outputs/'awt-dialogue-json').rglob('*.json')); assert len(json_outputs)==1
json.loads(json_outputs[0].read_text(encoding='utf-8-sig'))
sounds=list((outputs/'awt-audio').rglob('*.wav')); assert len(sounds)==1
with wave.open(str(sounds[0]),'rb') as stream:
    pcm={'Channels':stream.getnchannels(),'SampleRate':stream.getframerate(),'Frames':stream.getnframes()}
assert pcm['Frames']>0
fixtures={str(Path(value).name):hashlib.sha256(Path(value).read_bytes()).hexdigest() for value in sys.argv[2:]}
print(json.dumps({'GlbFiles':len(models),'GlbMeshes':len(model['meshes']),'PngFiles':len(pngs),
    'DialogueRows':len(dialogue)-1,'WavFiles':len(sounds),'Pcm':pcm,'FixtureSha256':fixtures,
    'BinarySha256':hashlib.sha256((root/'publish/awt/AweMultitool').read_bytes()).hexdigest()},indent=2))
PY
    ;;
awt-dialogue)
    dotnet build awt/tests/AweMultitool.Tests "${build[@]}" | tee evidence/awt-dialogue-build.log
    dotnet awt/tests/AweMultitool.Tests/bin/Release/net10.0/AweMultitool.Tests.dll --progress off --explicit on --filter-class '*DialogueAudioResolverTests' '*DialogueAudioCorpusTests' | tee evidence/awt-dialogue-tests.log
    dotnet publish awt/src/AweMultitool "${build[@]}" -f net10.0 -r linux-x64 --self-contained true -o "$validation_root/publish/awt" | tee evidence/awt-dialogue-publish.log
    binary="$validation_root/publish/awt/AweMultitool"
    verify_published_revisions "$binary"
    fixture="$(corpus_root awt)/Builds/SpongeBob SquarePants Lights Camera Pants (2005-9-16, PC - Final)/DATA1/Dialogue/BM_Front.sbt"
    "$binary" dialogue-audio "$fixture" --row 1 -o "$validation_root/converted/dialogue" > evidence/awt-dialogue-export.json
    if "$binary" dialogue-audio "$fixture" --row 1 -o "$validation_root/converted/dialogue" > evidence/awt-dialogue-overwrite.json; then
        echo 'An existing dialogue output was unexpectedly overwritten.' >&2; exit 1
    else
        status=$?; test "$status" -eq 1
    fi
    python3 - "$validation_root" <<'PY' | tee evidence/awt-dialogue-published-summary.json
import hashlib,json,sys,wave
from pathlib import Path
root=Path(sys.argv[1]); evidence=root/'evidence'
report=json.loads((evidence/'awt-dialogue-export.json').read_text()); refusal=json.loads((evidence/'awt-dialogue-overwrite.json').read_text())
assert report['schemaVersion']==1 and report['profile']=='lcp-pc-scene-vo-v1'
assert report['tableSha256']=='258dbede1741eedea8ffc20bb0fba3c89d9383418b27588461bc002e745beb21'
row=report['rows'][0]; assert len(report['rows'])==1 and row['lineIndex']==1 and row['status']=='Matched'
assert row['expectedPath']=='VO/BM_Front/BM_Frontaaa.sbv' and len(row['candidates'])==1
output=Path(report['exportedPath']); sha=hashlib.sha256(output.read_bytes()).hexdigest()
assert sha=='9019ca3385dbf7c7ad6bbc0950274a714aaf242b4eb0e76fc6a538e84ce81f63'
assert refusal['exportError'] and refusal['exportedPath'] is None
with wave.open(str(output),'rb') as stream:
    pcm={'Channels':stream.getnchannels(),'SampleRate':stream.getframerate(),'Frames':stream.getnframes()}
print(json.dumps({'MatchedOriginal':True,'OverwriteRefused':True,'AudioSha256':sha,'Pcm':pcm,
    'BinarySha256':hashlib.sha256((root/'publish/awt/AweMultitool').read_bytes()).hexdigest()},indent=2))
PY
    ;;
nmt)
    dotnet build nmt/tests/NeversoftMultitool.Tests "${build[@]}" | tee evidence/nmt-build.log
    dotnet nmt/tests/NeversoftMultitool.Tests/bin/Release/net10.0/NeversoftMultitool.Tests.dll --progress off --filter-class '*ExploreArchiveSourceTests' '*GltfModelExporterTests' '*GltfAuthoredNormalTests' '*GltfCollisionGroupExtrasTests' '*GltfSingularBindTests' '*GltfSkinnedTopologyTests' '*ModelExportServiceSkinningTests' | tee evidence/nmt-focused-tests.log
    dotnet publish nmt/src/NeversoftMultitool "${build[@]}" -f net10.0 -r linux-x64 --self-contained true -o "$validation_root/publish/nmt" | tee evidence/nmt-publish.log
    binary="$validation_root/publish/nmt/NeversoftMultitool"
    verify_published_revisions "$binary"
    "$binary" --no-gui --help > evidence/nmt-help.log
    records_checked=false
    if [[ "$(python3 -c 'import json; print(json.load(open("source-manifest.json")).get("nmtRecords", False))')" == True ]]; then
        # The documents contain original data. Only the counts and hashes go to host evidence.
        python3 -I -B validation/nmt-original-records-smoke.py "$binary" "$validation_root/converted/nmt-records" \
            --builds "$(corpus_root nmt)/Builds" | tee evidence/nmt-original-records.log
        records_checked=true
    fi
    corpus="$(corpus_root nmt)/Builds/Tony Hawk's Underground 2 (2004-10-5, PC - Final)/Installed/Tony Hawk's Underground 2/Game/Data/models/Animals/Anl_Pigeon"
    "$binary" mesh "$corpus/Anl_Pigeon.skin.xbx" --format glb -o "$validation_root/converted/nmt-pigeon" > evidence/nmt-published-mesh.log
    python3 - "$validation_root" "$corpus" "$records_checked" <<'PY' | tee evidence/nmt-published-summary.json
import hashlib,json,struct,sys
from pathlib import Path
root=Path(sys.argv[1]); corpus=Path(sys.argv[2])
outputs=list((root/'converted/nmt-pigeon').rglob('*.glb')); assert len(outputs)==1,outputs
data=outputs[0].read_bytes(); magic,version,size=struct.unpack_from('<III',data)
assert (magic,version,size)==(0x46546c67,2,len(data))
length,kind=struct.unpack_from('<II',data,12); assert kind==0x4e4f534a
model=json.loads(data[20:20+length]); triangles=0
for mesh in model['meshes']:
    for primitive in mesh['primitives']:
        assert primitive.get('mode',4)==4,primitive
        triangles+=model['accessors'][primitive['indices']]['count']//3
assert triangles==45,triangles
assert len(model['materials'])==1 and len(model['images'])==1
assert 'bufferView' in model['images'][0],model['images'][0]
sha=hashlib.sha256(data).hexdigest()
fixtures={path.name:hashlib.sha256(path.read_bytes()).hexdigest() for path in [corpus/'Anl_Pigeon.skin.xbx',corpus/'Anl_Pigeon.tex.xbx']}
print(json.dumps({'GlbFiles':len(outputs),'GlbBytes':len(data),'Triangles':triangles,'Materials':len(model['materials']),
    'EmbeddedImages':len(model['images']),'GlbSha256':sha,'MatchesSeptember2026WindowsExport':sha=='1ff16db1ebdcb694296e3018c6df7be1f7a9c2bdd26cf05b392255df7a189e6f',
    'OriginalRecordsChecked':sys.argv[3]=='true',
    'FixtureSha256':fixtures,'BinarySha256':hashlib.sha256((root/'publish/nmt/NeversoftMultitool').read_bytes()).hexdigest()},indent=2))
PY
    ;;
*) echo 'Unknown validation phase' >&2; exit 2;;
esac

if [ "$dependency_mode" = source-only ]; then
    python3 validation/verify-source-snapshot.py --root "$validation_root" "${required_projects[@]}" \
        | tee "evidence/source-only-$phase-final.json"
fi
