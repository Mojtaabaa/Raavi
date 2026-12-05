using System.IO.Compression;
using System.Text;
using Raavi.Migration.Confluence;

namespace Raavi.Tests.Migration;

public sealed class SiteXmlBackupSourceTests
{
    [Fact]
    public async Task ListCommentsAsync_reads_footer_and_reply_comments_from_entities_xml()
    {
        var archive = WriteArchive(
            """
            <?xml version="1.0" encoding="UTF-8"?>
            <hibernate-generic>
              <object class="Space" package="com.atlassian.confluence.spaces">
                <id name="id">1</id>
                <property name="key"><![CDATA[ENG]]></property>
                <property name="name"><![CDATA[Eng]]></property>
              </object>
              <object class="Page" package="com.atlassian.confluence.pages">
                <id name="id">100</id>
                <property name="space" class="Space" package="com.atlassian.confluence.spaces"><id name="id">1</id></property>
                <property name="title"><![CDATA[Home]]></property>
                <property name="version">1</property>
                <property name="position">0</property>
                <collection name="bodyContents" class="java.util.Collection">
                  <element class="BodyContent" package="com.atlassian.confluence.core"><id name="id">200</id></element>
                </collection>
              </object>
              <object class="BodyContent" package="com.atlassian.confluence.core">
                <id name="id">200</id>
                <property name="body"><![CDATA[<p>page</p>]]></property>
                <property name="content" class="Page" package="com.atlassian.confluence.pages"><id name="id">100</id></property>
              </object>
              <object class="Comment" package="com.atlassian.confluence.pages">
                <id name="id">501</id>
                <property name="containerContent" class="Page" package="com.atlassian.confluence.pages"><id name="id">100</id></property>
                <property name="creatorName"><![CDATA[sara]]></property>
                <property name="creationDate">2015-10-20 11:05:06.966</property>
              </object>
              <object class="BodyContent" package="com.atlassian.confluence.core">
                <id name="id">502</id>
                <property name="body"><![CDATA[<p>Hello comment</p>]]></property>
                <property name="content" class="Comment" package="com.atlassian.confluence.pages"><id name="id">501</id></property>
                <property name="bodyType">2</property>
              </object>
              <object class="Comment" package="com.atlassian.confluence.pages">
                <id name="id">503</id>
                <property name="containerContent" class="Page" package="com.atlassian.confluence.pages"><id name="id">100</id></property>
                <property name="parent" class="Comment" package="com.atlassian.confluence.pages"><id name="id">501</id></property>
                <property name="creatorName"><![CDATA[ali]]></property>
                <property name="creationDate">2015-10-21 08:00:00.000</property>
              </object>
              <object class="BodyContent" package="com.atlassian.confluence.core">
                <id name="id">504</id>
                <property name="body"><![CDATA[<p>Reply</p>]]></property>
                <property name="content" class="Comment" package="com.atlassian.confluence.pages"><id name="id">503</id></property>
              </object>
            </hibernate-generic>
            """);

        try
        {
            using var source = new SiteXmlBackupSource(archive);
            var comments = await source.ListCommentsAsync("100", CancellationToken.None);

            Assert.Equal(2, comments.Count);
            Assert.Contains(comments, c => c.Id == "501" && c.ParentId is null && c.StorageFormatBody.Contains("Hello comment", StringComparison.Ordinal));
            Assert.Contains(comments, c => c.Id == "503" && c.ParentId == "501" && c.AuthorKey == "ali");
        }
        finally
        {
            File.Delete(archive);
        }
    }

    private static string WriteArchive(string entitiesXml)
    {
        var path = Path.Combine(Path.GetTempPath(), $"raavi-xml-{Guid.NewGuid():N}.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("entities.xml");
            using var w = new StreamWriter(entry.Open(), Encoding.UTF8);
            w.Write(entitiesXml);
        }

        return path;
    }
}