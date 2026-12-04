namespace Fili.Peguwire.Translations.Languages;

public partial class English
{
    public string Handoff_Menu => "Start fresh with handoff…";
    public string Handoff_Title => "Start {0} fresh with a handoff?";
    public string Handoff_Body => "Peguwire types one request into {0}: to write what a new session needs to know into {1}, in its folder. Once that turn ends and the file is there, a new terminal starts the same agent fresh in that folder and asks it to read the file.\n\nOnce the fresh agent is up and has been asked to read the file, it takes {0}'s place in its pane and {0} is ended; it stays in the list, ended, until you remove it. If anything fails before that, {0} keeps running. Peguwire never reads the handoff.";
    public string Handoff_Saving => "Every request now sends {0} tokens; fresh, about {1}.";
    public string Handoff_Confirm => "Start fresh";
    public string Handoff_Asking => "Asking {0} for its handoff…";
    public string Handoff_Request => "Write a handoff for a fresh session into the file {0} in this folder: what the task is, what is done, the decisions made and why, what is open, and the next steps, with the files involved. Write only that file and start no other work.";
    public string Handoff_Read => "Read the handoff in {0} and continue from where it stopped.";
    public string Handoff_TypesFirst => "Typed into {0} first:";
    public string Handoff_TypesCommand => "Then typed into the new terminal:";
    public string Handoff_RunsCommand => "Then run in the new terminal:";
    public string Handoff_TypesRead => "Then typed into the fresh agent once it is up:";
    public string Handoff_StillWorking => "{0} is still working on its handoff, so nothing was started. Try again once it has finished.";
    public string Handoff_NotWritten => "{0} did not write {1}, so nothing was started. Its answer is in its terminal.";
    public string Handoff_CannotCheck => "Peguwire could not check whether {0} was written, so nothing was started.";
    public string Handoff_Started => "{0} started fresh with the handoff.";
    public string Handoff_ReadByHand => "{0} started, but its agent did not come up in time: ask it to read {1}.";
    public string Handoff_NotKnown => "Peguwire doesn't know what runs in {0}, so it can't start it fresh.";
    public string Handoff_Replaced => "{0} started fresh with the handoff in {1}'s place, and {1} was ended.";
    public string Handoff_NotEnded => "{0} started fresh with the handoff in {1}'s place, but {1} could not be ended: end it yourself.";
}
