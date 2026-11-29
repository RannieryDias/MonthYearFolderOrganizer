using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace MothYearFolderOrganizerFront.Tests;

public class OrganizerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly List<string> _statusMessages = new();
    private readonly Organizer _organizer = new Organizer();

    public OrganizerTests()
    {
        Directory.CreateDirectory(_root);
        _organizer.Origin = _root;
        _organizer.Destination = Path.Combine(_root, "Destino");
        _organizer.StatusUpdated += msg => _statusMessages.Add(msg);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, true);
        }
        catch { }
    }

    private string CreateFile(string relativePath, DateTime creationTime, DateTime lastWriteTime)
    {
        var fullPath = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
        File.WriteAllText(fullPath, "conteudo");
        File.SetCreationTime(fullPath, creationTime);
        File.SetLastWriteTime(fullPath, lastWriteTime);
        return fullPath;
    }

    [Fact]
    public void SearchFiles_GroupsFilesByYearMonth()
    {
        CreateFile("a.txt", new DateTime(2021, 3, 10), new DateTime(2021, 3, 10));
        CreateFile("b.txt", new DateTime(2021, 3, 20), new DateTime(2021, 3, 20));
        CreateFile("c.txt", new DateTime(2021, 4, 05), new DateTime(2021, 4, 05));
        CreateFile("d.txt", new DateTime(2022, 1, 01), new DateTime(2022, 1, 01));

        var files = Directory.GetFiles(_root, "*.*", SearchOption.AllDirectories);
        var result = _organizer.SearchFiles(files);

        Assert.Equal(3, result.Count);
        Assert.Equal(2, result["2021-03"].Count);
        Assert.Equal(1, result["2021-04"].Count);
        Assert.Equal(1, result["2022-01"].Count);
    }

    [Fact]
    public void SearchFiles_UsesEarlierOfCreationAndModificationDate()
    {
        var path = CreateFile("x.txt", new DateTime(2022, 6, 01), new DateTime(2022, 5, 01));
        var files = Directory.GetFiles(_root, "*.*", SearchOption.AllDirectories);
        var result = _organizer.SearchFiles(files);

        Assert.Single(result);
        Assert.Contains(path, result["2022-05"]);
    }

    [Fact]
    public async Task CopiarArquivosEmPastasAsync_CopiesFilesIntoYearMonthFolders()
    {
        var p1 = CreateFile("2021-03/a.txt", new DateTime(2021, 3, 10), new DateTime(2021, 3, 10));
        var p2 = CreateFile("2021-04/b.txt", new DateTime(2021, 4, 05), new DateTime(2021, 4, 05));
        var p3 = CreateFile("2021-03/c.txt", new DateTime(2021, 3, 20), new DateTime(2021, 3, 20));

        var filesByDate = _organizer.SearchFiles(new[] { p1, p2, p3 });

        await _organizer.CopiarArquivosEmPastasAsync(filesByDate, new[] { p1, p2, p3 }, CancellationToken.None);

        Assert.True(File.Exists(Path.Combine(_organizer.Destination, "2021-03", "a.txt")));
        Assert.True(File.Exists(Path.Combine(_organizer.Destination, "2021-03", "c.txt")));
        Assert.True(File.Exists(Path.Combine(_organizer.Destination, "2021-04", "b.txt")));
    }

    [Fact]
    public async Task CopiarArquivosEmPastasAsync_RenamesDuplicateFiles()
    {
        var p1 = CreateFile("dup/a.txt", new DateTime(2021, 3, 10), new DateTime(2021, 3, 10));
        var p2 = CreateFile("dup/b.txt", new DateTime(2021, 3, 10), new DateTime(2021, 3, 10));
        Directory.CreateDirectory(Path.Combine(_organizer.Destination, "2021-03"));
        File.WriteAllText(Path.Combine(_organizer.Destination, "2021-03", "a.txt"), "existente");

        var filesByDate = _organizer.SearchFiles(new[] { p1, p2 });

        await _organizer.CopiarArquivosEmPastasAsync(filesByDate, new[] { p1, p2 }, CancellationToken.None);

        Assert.True(File.Exists(Path.Combine(_organizer.Destination, "2021-03", "a.txt")));
        Assert.True(File.Exists(Path.Combine(_organizer.Destination, "2021-03", "a_1.txt")));
        Assert.True(File.Exists(Path.Combine(_organizer.Destination, "2021-03", "b.txt")));
    }

    [Fact]
    public async Task CopiarArquivosEmPastasAsync_ThrowsOnCancellation()
    {
        var p1 = CreateFile("a.txt", new DateTime(2021, 3, 10), new DateTime(2021, 3, 10));
        var filesByDate = _organizer.SearchFiles(new[] { p1 });

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _organizer.CopiarArquivosEmPastasAsync(filesByDate, new[] { p1 }, cts.Token));
    }
}