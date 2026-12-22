namespace Fili.Peguwire.Translations.Languages;

public partial class Portuguese
{
    public string Remove_Title => "Remover {0} «{1}» da lista?";
    public string Remove_Body => "O registo e o último ecrã desaparecem, para todos os clientes do Herdr. O programa já terminou.";
    public string Restart_Title => "Reiniciar o Herdr Core em seu nome?";
    public string Restart_Body => "O Windows pede permissão para parar o Herdr Core que está a correr como administrador, e ele volta a iniciar em seu nome. Os programas dele terminam; os terminais mantidos com keep regressam como shells novas. Os dispositivos emparelhados por SSH passam a iniciá-lo em seu nome.";
    public string Restart_Action => "Reiniciar";
    public string Restart_Declined => "A permissão do Windows foi recusada: o Herdr Core continua como administrador.";
    public string Restart_Failed => "Não foi possível reiniciar o Herdr Core aqui. Pare-o com hc server stop num terminal elevado e depois execute hc server start num terminal normal.";
    public string Rebooted_Notice => "{0} terminais terminaram quando este computador reiniciou.";
    public string Rebooted_NoticeOn => "{0} terminais em {1} terminaram quando ele reiniciou.";
    public string Rebooted_Review => "Iniciá-los de novo…";
    public string Rebooted_Title => "Iniciar {0} terminais de novo?";
    public string Rebooted_Body => "Cada um recomeça no seu lugar, com o agente de volta à sessão que terminou, e o registo terminado é retirado assim que o novo estiver a correr.";
    public string Rebooted_Confirm => "Iniciar de novo";
    public string Role_Menu => "Função…";
    public string Role_Title => "Dar uma função a este terminal";
    public string Role_Hint => "Uma função identifica este terminal nas mensagens, como lead, e mantém-se quando é iniciado de novo. Deixe vazio para nenhuma.";
    public string Role_Invalid => "“{0}” não é uma função: uma letra, depois letras, algarismos ou hífenes, no máximo {1}, e não um endereço como t7.";
    public string Role_Taken => "{0} já tem a função {1}. Retire-a primeiro a esse terminal.";
    public string Role_Row => "função {0}";
}
