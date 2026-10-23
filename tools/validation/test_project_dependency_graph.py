"""Exercise source declaration graphs without an SDK, package restore or game inputs."""
import importlib.util
import json
from pathlib import Path
import subprocess
import tempfile
import unittest


SPEC = importlib.util.spec_from_file_location("project_dependency_graph", Path(__file__).with_name("project-dependency-graph.py"))
GRAPH = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(GRAPH)


class ProjectDependencyGraphTests(unittest.TestCase):
    """Use tiny local Git inputs to check real catalog discovery, XML conditions and resolution boundaries."""

    def setUp(self):
        """Create two test-owned roots, with no commits, clones or payload copies."""
        parent = Path(__file__).resolve().parents[2] / "TestOutput/project-dependency-graph-fixtures"
        parent.mkdir(parents=True, exist_ok=True)
        self.temporary = tempfile.TemporaryDirectory(dir=parent)
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name).resolve()
        self.assertTrue(self.root.is_relative_to(parent.resolve()))
        self.app = self.root / "app"
        self.shared = self.root / "shared"
        for path in (self.app, self.shared):
            path.mkdir()
            subprocess.run(["git", "init", "-q", str(path)], check=True, capture_output=True)

    def write(self, root, relative, text):
        """Write a small declared project inside the exact fixture root."""
        path = root / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")
        return path

    def graph(self):
        """Read only the two admitted fixture roots."""
        return GRAPH.inventory({"App": self.app, "Shared": self.shared})

    def test_conditions_namespaces_and_metadata_are_preserved(self):
        """A literal cross-root target keeps both ItemGroup and item conditions plus raw metadata."""
        self.write(self.app, "App.csproj", '''<Project xmlns="urn:msbuild"><ItemGroup Condition="$(Windows)">
<ProjectReference Include="../shared/Core.csproj" Condition="$(Enabled)"><ReferenceOutputAssembly>false</ReferenceOutputAssembly></ProjectReference>
</ItemGroup></Project>''')
        self.write(self.shared, "Core.csproj", "<Project />")
        result = self.graph()
        row = result["references"][0]
        self.assertEqual("App/App.csproj", row["from"])
        self.assertEqual("Shared/Core.csproj", row["to"])
        self.assertEqual(["$(Windows)", "$(Enabled)"], row["conditions"])
        self.assertEqual("false", row["metadata"][0]["text"])
        self.assertIn('style=dashed,label="conditional"', GRAPH.dot(result))

    def test_expressions_missing_targets_and_external_paths_remain_unresolved(self):
        """Unknown expressions cannot become guessed edges or cause reading outside the allowed roots."""
        self.write(self.root, "external.csproj", "malformed XML must never be read")
        self.write(self.app, "App.csproj", '''<Project><ItemGroup>
<ProjectReference Include="$(Unknown)/A.csproj"/><ProjectReference Include="*.csproj"/>
<ProjectReference Include="missing.csproj"/><ProjectReference Include="../external.csproj"/>
</ItemGroup></Project>''')
        result = self.graph()
        self.assertCountEqual(["unevaluated-expression", "unevaluated-expression", "missing-literal-target",
                               "outside-allowed-source-roots"], [row["status"] for row in result["references"]])
        self.assertTrue(all("to" not in row for row in result["references"]))

    def test_edits_and_imports_are_not_fabricated_as_project_edges(self):
        """Update/Remove and imported items stay unevaluated declarations."""
        self.write(self.app, "App.csproj", '''<Project><Import Project="generated.props" Condition="$(UseIt)"/>
<ItemGroup><ProjectReference Update="A.csproj"/><ProjectReference Remove="B.csproj"/></ItemGroup></Project>''')
        result = self.graph()
        self.assertTrue(all(row["status"] == "metadata-edit-not-an-include" for row in result["references"]))
        self.assertEqual("generated.props", result["imports"][0]["attributes"]["Project"])
        self.assertEqual(["$(UseIt)"], result["imports"][0]["conditions"])

    def test_otherwise_and_compound_expressions_remain_conditional_or_unevaluated(self):
        """Implicit branches are not unconditional, and semicolons inside expressions do not invent paths."""
        self.write(self.shared, "Core.csproj", "<Project />")
        self.write(self.app, "App.csproj", '''<Project><Choose><When Condition="$(Enabled)"><ItemGroup>
<ProjectReference Include="$([Test]::Method('a;b'))"/></ItemGroup></When><Otherwise><ItemGroup>
<ProjectReference Include="../shared/Core.csproj"/></ItemGroup></Otherwise></Choose></Project>''')
        result = self.graph()
        self.assertEqual(2, len(result["references"]))
        literal = next(row for row in result["references"] if row["status"] == "literal-target")
        self.assertEqual(["Otherwise"], literal["branches"])
        self.assertEqual([], literal["conditions"])
        self.assertEqual(1, GRAPH.dot(result).count('label="conditional"'))

    def test_literal_closure_reaches_ignored_pinned_sources_without_scanning_them(self):
        """An explicitly referenced Shared copy is read even when it is excluded from the parent's Git catalog."""
        self.write(self.app, ".gitignore", "shared/\n")
        self.write(self.app, "App.csproj", '<Project><ItemGroup><ProjectReference Include="shared/Core.csproj"/></ItemGroup></Project>')
        self.write(self.app, "shared/Core.csproj", "<Project />")
        self.write(self.app, "shared/Unused.csproj", "malformed XML is not a reachable dependency")
        result = self.graph()
        self.assertEqual(["App/App.csproj", "App/shared/Core.csproj"], [row["id"] for row in result["projects"]])

    def test_reports_are_deterministic_hashed_and_dot_escaped(self):
        """Repeated source reads match exactly and DOT identifiers cannot be injected by a root label."""
        project = self.write(self.app, "App.csproj", "<Project />")
        first = self.graph()
        self.assertEqual(first, self.graph())
        project.write_text("<Project><PropertyGroup /></Project>", encoding="utf-8")
        second = self.graph()
        self.assertNotEqual(first["projects"][0]["sha256"], second["projects"][0]["sha256"])
        graph = GRAPH.inventory({'App"label': self.app})
        self.assertIn(json.dumps('App"label/App.csproj'), GRAPH.dot(graph))


if __name__ == "__main__":
    unittest.main()
