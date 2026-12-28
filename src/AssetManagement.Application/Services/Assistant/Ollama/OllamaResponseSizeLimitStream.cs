using System;
using System.IO;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    internal sealed class OllamaResponseSizeLimitStream : Stream
    {
        private readonly Stream _inner;
        private readonly int _maxBytes;
        private int _readBytes;

        public OllamaResponseSizeLimitStream(Stream inner, int maxBytes)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _maxBytes = maxBytes > 0 ? maxBytes : 8 * 1024 * 1024;
        }

        public override bool CanRead => _inner.CanRead;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = _inner.Read(buffer, offset, count);
            Track(read);
            return read;
        }

        public override async System.Threading.Tasks.Task<int> ReadAsync(byte[] buffer, int offset, int count, System.Threading.CancellationToken cancellationToken)
        {
            var read = await _inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
            Track(read);
            return read;
        }

        private void Track(int read)
        {
            if (read <= 0)
            {
                return;
            }

            _readBytes += read;
            if (_readBytes > _maxBytes)
            {
                throw new OllamaUnreachableException("Ollama response exceeded the size limit.");
            }
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}