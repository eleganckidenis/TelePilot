namespace TelePilot.Epg.Services;

public interface IEpgDataSource
{
    string Description { get; }

    ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default);
}

public sealed class FileEpgDataSource : IEpgDataSource
{
    private readonly string _path;

    public FileEpgDataSource(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        _path = Path.GetFullPath(path);
        Description = Path.GetFileName(_path);
    }

    public string Description { get; }
    internal string FullPath => _path;

    public ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Stream stream = new FileStream(
            _path,
            new FileStreamOptions
            {
                Access = FileAccess.Read,
                Mode = FileMode.Open,
                Share = FileShare.Read,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
            });
        return ValueTask.FromResult(stream);
    }
}

public sealed class MemoryEpgDataSource : IEpgDataSource
{
    private readonly byte[] _content;

    public MemoryEpgDataSource(ReadOnlySpan<byte> content, string description = "in-memory XMLTV")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        _content = content.ToArray();
        Description = description.Trim();
    }

    public string Description { get; }

    public ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<Stream>(new MemoryStream(_content, writable: false));
    }
}

public sealed class HttpEpgDataSource : IEpgDataSource
{
    private readonly HttpClient _httpClient;
    private readonly Uri _uri;

    public HttpEpgDataSource(HttpClient httpClient, Uri uri)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("The EPG address must be an absolute HTTP or HTTPS URI.", nameof(uri));
        }

        _httpClient = httpClient;
        _uri = uri;
        // XMLTV paths can contain credentials as well as query parameters.
        // Descriptions flow into status/cache diagnostics, so expose no URL.
        Description = "HTTP XMLTV";
    }

    public string Description { get; }
    internal Uri Location => _uri;

    public async ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        // ResponseHeadersRead ends HttpClient's timeout after headers. Keep the
        // same deadline alive while the XML parser streams the body as well.
        var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lifetime.CancelAfter(_httpClient.Timeout);
        HttpResponseMessage? response = null;
        try
        {
            response = await _httpClient.GetAsync(_uri, HttpCompletionOption.ResponseHeadersRead, lifetime.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            Stream content = await response.Content.ReadAsStreamAsync(lifetime.Token).ConfigureAwait(false);
            return new HttpResponseReadStream(content, response, lifetime, cancellationToken);
        }
        catch
        {
            try { response?.Dispose(); }
            finally { lifetime.Dispose(); }
            throw;
        }
    }

    private sealed class HttpResponseReadStream : Stream
    {
        private readonly Stream _content;
        private readonly HttpResponseMessage _response;
        private readonly CancellationTokenSource _lifetime;
        private readonly CancellationToken _callerCancellation;
        private bool _disposed;

        public HttpResponseReadStream(
            Stream content, HttpResponseMessage response, CancellationTokenSource lifetime, CancellationToken callerCancellation)
        {
            _content = content;
            _response = response;
            _lifetime = lifetime;
            _callerCancellation = callerCancellation;
        }

        public override bool CanRead => !_disposed && _content.CanRead;

        public override bool CanSeek => !_disposed && _content.CanSeek;

        public override bool CanWrite => false;

        public override long Length => _content.Length;

        public override long Position
        {
            get => _content.Position;
            set => _content.Position = value;
        }

        public override void Flush() => _content.Flush();

        public override int Read(byte[] buffer, int offset, int count) =>
            _content.Read(buffer, offset, count);

        public override int Read(Span<byte> buffer) => _content.Read(buffer);

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!cancellationToken.CanBeCanceled || cancellationToken == _callerCancellation)
            {
                return await _content.ReadAsync(buffer, _lifetime.Token).ConfigureAwait(false);
            }

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token, cancellationToken);
            return await _content.ReadAsync(buffer, linked.Token).ConfigureAwait(false);
        }

        public override long Seek(long offset, SeekOrigin origin) => _content.Seek(offset, origin);

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                try { _response.Dispose(); }
                finally { _lifetime.Dispose(); }
            }

            _disposed = true;
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                try { await _content.DisposeAsync().ConfigureAwait(false); }
                finally
                {
                    try { _response.Dispose(); }
                    finally { _lifetime.Dispose(); }
                }
            }

            await base.DisposeAsync().ConfigureAwait(false);
            GC.SuppressFinalize(this);
        }
    }
}
