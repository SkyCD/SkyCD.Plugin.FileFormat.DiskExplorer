# Disk Explorer Professional 3.70.00 test catalog

The files came from the [SkyCD issue #2804 attachment](https://github.com/SkyCD/SkyCD/issues/2804).
Disk Explorer Professional 3.70.00 on Windows 11 generated each file from a synthetic NTFS fixture
volume with 4,861 disk files and 159 directories. The DED, XML, CSV, TSV, HTML index and 230 HTML
directory pages are byte-for-byte copies. Thumbnail pages and image assets are omitted. The
content importer needs only the directory pages to reconstruct the tree.

The unmodified DED fixture contains the test machine's Windows account and computer name starting
at byte 733,322, as documented in the issue. The native reader imports catalog entries and skips
the source machine's identity fields.

The XML counts 4,851 file records, 70 archive records, 159 folder records and one volume record.
The DED reader independently recovers the same counts. XML, CSV and TSV expand the archive
members even though those members are excluded from the volume's declared file count. Every
attached CSV line has eight fields, so a separate malformed example tests the unquoted-comma
diagnostic.
