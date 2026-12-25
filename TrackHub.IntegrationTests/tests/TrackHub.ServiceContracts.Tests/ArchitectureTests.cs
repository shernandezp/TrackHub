// Copyright (c) 2026 Sergio Hernandez. All rights reserved.
//
//  Licensed under the Apache License, Version 2.0 (the "License").
//  You may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.
//

using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using Common.Domain.Constants;

namespace TrackHub.ServiceContracts.Tests;

[TestFixture]
public class ArchitectureTests
{
    private const string Common = "TrackHubCommon";

    private static readonly string Root = FindRepositoryRoot();

    private static readonly string[] ServiceProjects =
        [.. Directory.GetDirectories(Root, "TrackHub*")
            .Select(service => Path.Combine(service, "src"))
            .Where(Directory.Exists)
            .SelectMany(source => Directory.GetFiles(source, "*.csproj", SearchOption.AllDirectories))
            .Select(project => Path.GetRelativePath(Root, project).Replace('\\', '/'))
            .Where(project => ServiceOf(project) is not (Common or "TrackHub.IntegrationTests"))];

    [TestCase("en")]
    [TestCase("es")]
    public void EveryBackgroundJob_HasANameInThePortal(string language)
    {
        using var locale = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "TrackHub.Portal/src/locales", $"{language}.json")));
        var names = locale.RootElement.GetProperty("platformStatus").GetProperty("jobs").GetProperty("names").EnumerateObject().Select(name => name.Name);

        var jobs = typeof(BackgroundJobKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => field.GetRawConstantValue())
            .OfType<string>();

        Assert.That(jobs.Except(names), Is.Empty);
    }

    [Test]
    public void AService_ReferencesOnlyItselfAndCommon()
        => AssertNoReference((from, to) => ServiceOf(to) != ServiceOf(from) && ServiceOf(to) != Common);

    [Test]
    public void TheDomain_ReferencesNothingButCommon()
        => AssertNoReference((from, to) => LayerOf(from) == "Domain" && ServiceOf(to) != Common);

    [Test]
    public void TheApplication_DoesNotReferenceInfrastructureOrWeb()
        => AssertNoReference((from, to) => LayerOf(from) == "Application" && ServiceOf(to) != Common && LayerOf(to) != "Domain");

    [Test]
    public void InfrastructureAdapters_DoNotReferenceTheHost()
        => AssertNoReference((from, to) => LayerOf(from) == "Infrastructure" && LayerOf(to) == "Web");

    [Test]
    public void ScheduledJobs_RunOnTheSharedHost()
    {
        string[] dispatchers = ["ScheduledJobHost.cs", "SyncDispatchService.cs"];

        Assert.That(
            Directory.GetDirectories(Root, "TrackHub*")
                .Select(service => Path.Combine(service, "src"))
                .Where(Directory.Exists)
                .SelectMany(source => Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
                .Where(file => !dispatchers.Contains(Path.GetFileName(file)) && File.ReadAllText(file).Contains(": BackgroundService")),
            Is.Empty);
    }

    private static void AssertNoReference(Func<string, string, bool> isForbidden)
    {
        Assert.That(ServiceProjects, Is.Not.Empty);
        Assert.That(
            ServiceProjects.SelectMany(from => ReferencesOf(from).Where(to => isForbidden(from, to)).Select(to => $"{from} -> {to}")),
            Is.Empty);
    }

    private static IEnumerable<string> ReferencesOf(string project)
    {
        var path = Path.Combine(Root, project);

        return XDocument.Load(path).Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")!.Value.Replace("$(RepoRoot)", Root + "/").Replace('\\', '/'))
            .Select(include => Path.GetFullPath(include, Path.GetDirectoryName(path)!))
            .Select(target => Path.GetRelativePath(Root, target).Replace('\\', '/'));
    }

    private static string ServiceOf(string project) => project.Split('/')[0];

    private static string LayerOf(string project) => project.Split('/')[2];

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TrackHub.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
