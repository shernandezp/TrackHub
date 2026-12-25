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

using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace TrackHub.ServiceContracts.Tests;

/// <summary>
/// Services read each other's tables through read-only mappings of their own. Each of those mappings must match the
/// table as its owner defines it: otherwise a rename in one service only fails, at run time, in another.
/// </summary>
[TestFixture]
public class SharedTableTests
{
    private static readonly IReadOnlyList<(string Service, ITable Table, bool Owned)> Tables =
        [.. ServiceAssemblies().SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsSubclassOf(typeof(DbContext)) && !type.IsAbstract)
            .SelectMany(TablesOf)];

    [Test]
    public void ATableReadFromAnotherService_MatchesItsOwner()
    {
        var owners = Tables.Where(t => t.Owned).GroupBy(t => NameOf(t.Table)).ToDictionary(g => g.Key, g => g.First().Table);
        var broken = Tables.Where(t => !t.Owned)
            .SelectMany(t => owners.TryGetValue(NameOf(t.Table), out var owner)
                ? t.Table.Columns.Select(column => Difference(column, owner.FindColumn(column.Name))).OfType<string>()
                    .Select(difference => $"{t.Service} -> {NameOf(t.Table)}.{difference}")
                : [$"{t.Service} -> {NameOf(t.Table)}: no service owns it"]);

        Assert.That(owners, Is.Not.Empty);
        Assert.That(broken.Order(), Is.Empty);
    }

    private static string? Difference(IColumn read, IColumn? owned)
        => owned is null ? $"{read.Name}: does not exist"
            : KindOf(read) != KindOf(owned) ? $"{read.Name}: read as {read.StoreType}, defined as {owned.StoreType}"
            : null;

    private static string KindOf(IColumn column)
    {
        var kind = column.StoreType.Split('(')[0];
        return kind switch
        {
            "character varying" or "character" or "citext" => "text",
            "smallint" => "integer",
            _ => kind,
        };
    }

    private static string NameOf(ITable table) => $"{table.Schema}.{table.Name}";

    private static IEnumerable<(string, ITable, bool)> TablesOf(Type contextType)
    {
        var builder = (DbContextOptionsBuilder)Activator.CreateInstance(typeof(DbContextOptionsBuilder<>).MakeGenericType(contextType))!;
        builder.UseNpgsql("Host=unused", npgsql => npgsql.UseNetTopologySuite());
        using var context = (DbContext)Activator.CreateInstance(contextType, builder.Options)!;

        return [.. context.GetService<IDesignTimeModel>().Model.GetRelationalModel().Tables
            .Select(table => (contextType.Assembly.GetName().Name!, table, table.EntityTypeMappings.Any(m => !((IEntityType)m.TypeBase).IsTableExcludedFromMigrations())))];
    }

    private static IEnumerable<Assembly> ServiceAssemblies()
        => Directory.GetFiles(AppContext.BaseDirectory, "TrackHub.*.dll")
            .Where(file => !Path.GetFileName(file).StartsWith("TrackHub.ServiceContracts", StringComparison.Ordinal))
            .Select(Assembly.LoadFrom);
}
