namespace UniversalSend.Models.Data
{
    public class UniversalSendFile
    {
        public string Id { get; set; }
        public string FileName { get; set; }
        public long Size { get; set; }
        public string Text { get; set; }

        public string FileType { get; set; }
        public string TransferToken { get; set; }
    }
}
