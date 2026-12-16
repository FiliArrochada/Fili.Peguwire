namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string Voice_Unavailable { get; }
    string Voice_CanDownload { get; }
    string Voice_Download { get; }
    string Voice_Downloading { get; }
    string Voice_ModelOffer { get; }
    string Voice_ModelDownload { get; }
    string Voice_ModelDownloading { get; }
    string Voice_ModelRemove { get; }
    string Voice_ModelRemoved { get; }
    string Voice_ModelNotRemoved { get; }
    string Voice_Downloaded { get; }
    string Voice_DownloadScheduled { get; }
    string Voice_DownloadFailed { get; }
    string Voice_MicRefused { get; }
    string Voice_HeardNothing { get; }
    string Voice_Heard { get; }
    string Voice_YesApprovesNothing { get; }
    string Voice_Talk { get; }
    string Voice_Listening { get; }
}
