using DotnetAffected.Abstractions;
using DotnetAffected.Testing.Utils;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace DotnetAffected.Core.Tests
{
    /// <summary>
    /// A ProjectReference passing global properties makes MSBuild add a second graph node for the same
    /// project file. Each node only knows the projects referencing it with those properties, so
    /// following just one of them loses the projects hanging off the other.
    /// </summary>
    public class ProjectReferencedWithGlobalPropertiesTests : BaseRepositoryTest
    {
        private const string Library = "Library";
        private const string Middle = "Middle";
        private const string PlainConsumer = "PlainConsumer";
        private const string ConsumerWithProperties = "ConsumerWithProperties";

        [Fact]
        public void When_assuming_changes_consumers_of_every_node_should_be_affected()
        {
            CreateConsumersOf(Library);
            this.Repository.StageAndCommit();

            var summary = new AffectedExecutor(
                new AffectedOptions(this.Repository.Path, assumeChanges: new[] { Library })).Execute();

            AssertAffected(summary, PlainConsumer, ConsumerWithProperties);
        }

        [Fact]
        public async Task When_files_change_consumers_of_every_node_should_be_affected()
        {
            CreateConsumersOf(Library);
            this.Repository.StageAndCommit();
            await this.Repository.CreateTextFileAsync(Path.Combine(Library, "Added.cs"), "// added");

            var summary = new AffectedExecutor(new AffectedOptions(this.Repository.Path)).Execute();

            AssertAffected(summary, PlainConsumer, ConsumerWithProperties);
        }

        [Fact]
        public void When_an_intermediate_project_has_many_nodes_consumers_of_each_should_be_affected()
        {
            CreateConsumersOf(Middle);
            this.Repository.CreateCsProject(Middle, p => p.AddProjectDependency(PathTo(Library)));
            this.Repository.StageAndCommit();

            var summary = new AffectedExecutor(
                new AffectedOptions(this.Repository.Path, assumeChanges: new[] { Library })).Execute();

            AssertAffected(summary, Middle, PlainConsumer, ConsumerWithProperties);
        }

        private void CreateConsumersOf(string project)
        {
            this.Repository.CreateCsProject(Library);
            this.Repository.CreateCsProject(PlainConsumer, p => p.AddProjectDependency(PathTo(project)));
            this.Repository.CreateCsProject(ConsumerWithProperties, p => p.AddItem(
                "ProjectReference",
                PathTo(project),
                new Dictionary<string, string> { ["Properties"] = "UseAppHost=false" }));
        }

        private static string PathTo(string project)
            => Path.Combine("..", project, $"{project}.csproj");

        private static void AssertAffected(AffectedSummary summary, params string[] expected)
        {
            Assert.Equal(Library, Assert.Single(summary.ProjectsWithChangedFiles).GetProjectName());
            Assert.Equal(
                expected.OrderBy(name => name),
                summary.AffectedProjects.Select(node => node.GetProjectName()).OrderBy(name => name));
        }
    }
}
