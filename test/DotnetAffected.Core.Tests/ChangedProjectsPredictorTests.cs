using DotnetAffected.Abstractions;
using DotnetAffected.Testing.Utils;
using Microsoft.Build.Graph;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace DotnetAffected.Core.Tests
{
    public class ChangedProjectsPredictorTests : BaseDotnetAffectedTest
    {
        private ProjectGraph _graph;

        private IChangedProjectsProvider Provider => new PredictionChangedProjectsProvider(Graph, Options);

        private ProjectGraph Graph => _graph ??= new ProjectGraphFactory(Options).BuildProjectGraph();

        [Fact]
        public void FindProjectsForProjectFile_WithNonNormalizedRepositoryPath_ShouldFindProject()
        {
            var project = Repository.CreateCsProject("Library");
            // Git Bash uses forward slashes on Windows. A dot segment exercises the
            // same prefix mismatch on platforms where forward slashes are native.
            var repositoryPath = Path.Combine(Repository.Path, ".").Replace('\\', '/');
            var provider = new PredictionChangedProjectsProvider(Graph, new AffectedOptions(repositoryPath));

            var changed = provider.GetReferencingProjects(new[] { project.FullPath });

            Assert.Equal(project.FullPath, Assert.Single(changed).GetFullPath());
        }

        [Fact]
        public async Task FindProjectsForFilePaths_ShouldFindSingleProject()
        {
            // Arrange
            var project1 = Repository.CreateCsProject("context/Project1");

            Repository.CreateCsProject("context/Project2");

            var targetFilePath = Path.Combine(project1.DirectoryPath, "file.cs");
            await this.Repository.CreateTextFileAsync(targetFilePath, "// Initial content");

            // Act
            var projects = this.Provider.GetReferencingProjects(new[] { targetFilePath, })
                .ToArray();

            // Assert
            var project1Node = Graph.FindNodeByPath(project1.FullPath);
            Assert.Single(projects);
            Assert.Equal(project1Node, projects.Single());
        }

        [Fact]
        public async Task FindProjectsForFilePaths_WithMultipleFiles_ShouldFindSingleProject()
        {
            // Arrange
            var project1 = Repository.CreateCsProject("context/Project1");

            Repository.CreateCsProject("context/Project2");

            var targetFilePath = Path.Combine(project1.DirectoryPath, "file.cs");
            await this.Repository.CreateTextFileAsync(targetFilePath, "// Initial content");

            var targetFilePath2 = Path.Combine(project1.DirectoryPath, "file2.cs");
            await this.Repository.CreateTextFileAsync(targetFilePath2, "// Other content");

            // Act
            var projects = this.Provider.GetReferencingProjects(new[] { targetFilePath, targetFilePath2 })
                .ToArray();

            // Assert
            var project1Node = Graph.FindNodeByPath(project1.FullPath);
            Assert.Single(projects);
            Assert.Equal(project1Node, projects.Single());
        }

        [Fact]
        public async Task FindProjectsForFilePaths_ShouldFindMultipleProject()
        {
            // Arrange
            var project1 = Repository.CreateCsProject("context/Project1");

            var project2 = Repository.CreateCsProject("context/Project2");

            var targetFilePath = Path.Combine(project1.DirectoryPath, "file.cs");
            await this.Repository.CreateTextFileAsync(targetFilePath, "// Initial content");

            var targetFilePath2 = Path.Combine(project2.DirectoryPath, "file.cs");
            await this.Repository.CreateTextFileAsync(targetFilePath2, "// Initial content");

            // Act
            var projects = this.Provider.GetReferencingProjects(new[] { targetFilePath, targetFilePath2 })
                .OrderBy(p => p.GetProjectName())
                .ToArray();

            // Assert
            var project1Node = Graph.FindNodeByPath(project1.FullPath);
            var project2Node = Graph.FindNodeByPath(project2.FullPath);

            Assert.Collection(projects,
                p => Assert.Equal(project1Node, p),
                p => Assert.Equal(project2Node, p));
        }

        /// <summary>
        /// Covers the case where the project references a file outside the project directory
        /// using paths that are not normalized.
        /// affected should compare paths normmalized (Path.GetFullPath) so that the comparison works.
        /// </summary>
        [Fact]
        public async Task FindProjectsWithNonFullPathFilePaths_ShouldFindSingleProject()
        {
            // Arrange
            var project1 = Repository.CreateCsProject("context/Project1", p =>
            {
                p.AddItem("None", Path.Combine(Repository.Path, "context/Project1", "../../subdir/file.json"));
            });

            var targetFilePath = Path.Join(this.Repository.Path, "/subdir/", "file.json");
            Directory.CreateDirectory(Path.Join(this.Repository.Path, "/subdir/"));
            await this.Repository.CreateTextFileAsync(targetFilePath, "// Initial content");

            // Act
            var projects = this.Provider.GetReferencingProjects(new[] { targetFilePath, })
                .ToArray();

            // Assert
            Assert.Single(projects);

            var project1Node = Graph.FindNodeByPath(project1.FullPath);
            Assert.Equal(project1Node, projects.Single());
        }
    }
}
