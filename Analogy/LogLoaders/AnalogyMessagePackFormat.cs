using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using Analogy.Managers;
using MessagePack;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Analogy.LogLoaders
{
    public class AnalogyMessagePackFormat
    {
        private static readonly MessagePackFormatterResolver MessagePackResolver =
            new MessagePackFormatterResolver(MessagePackFormatterFactory.Default.WithContractless());
        private static readonly MessagePackSerializerOptions MessagePackOptions =
            new MessagePackSerializerOptions(MessagePackResolver);

        public async Task<IEnumerable<IAnalogyLogMessage>> ReadFromFile(string fileName, CancellationToken token, ILogMessageCreatedHandler messageHandler)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                AnalogyLogMessage empty = new AnalogyLogMessage($"File is null or empty. Aborting.",
                    AnalogyLogLevel.Critical, AnalogyLogClass.General, "Analogy", "None")
                {
                    Source = "Analogy",
                    Module = Process.GetCurrentProcess().ProcessName,
                };
                messageHandler.AppendMessage(empty, Utils.GetFileNameAsDataSource(fileName));
                return new List<AnalogyLogMessage>() { empty };
            }

            return await Task<IEnumerable<IAnalogyLogMessage>>.Factory.StartNew(() =>
            {
                try
                {
                    byte[] data = File.ReadAllBytes(fileName);
                    var messages = MessagePackSerializer.Deserialize<List<AnalogyLogMessage>>(data, MessagePackOptions).Cast<IAnalogyLogMessage>().ToList();
                    messageHandler.AppendMessages(messages, Utils.GetFileNameAsDataSource(fileName));
                    return messages;
                }
                catch (Exception ex)
                {
                    AnalogyLogMessage empty =
                        new AnalogyLogMessage($"File {fileName} is empty or corrupted. Error: {ex.Message}",
                            AnalogyLogLevel.Error, AnalogyLogClass.General, "Analogy", "None")
                        {
                            Source = "Analogy",
                            Module = Process.GetCurrentProcess().ProcessName,
                        };
                    AnalogyLogManager.Instance.LogErrorMessage(empty);
                    messageHandler.AppendMessage(empty, Utils.GetFileNameAsDataSource(fileName));
                    return new List<AnalogyLogMessage>() { empty };
                }
            }, token);
        }

        public Task Save(List<IAnalogyLogMessage> messages, string fileName)
            => Task.Factory.StartNew(() =>
            {
                List<AnalogyLogMessage> serializableMessages = messages.Cast<AnalogyLogMessage>().ToList();
                var data = MessagePackSerializer.Serialize(serializableMessages, MessagePackOptions);

                //write string to file
                File.WriteAllBytes(fileName, data);
            });
    }
}