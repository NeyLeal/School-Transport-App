using System.Collections.Frozen;

namespace SchoolTransport.Application.Common;

internal static class SenhasComuns
{
    private static readonly FrozenSet<string> Lista = new[]
    {
        "12345678", "123456789", "1234567890", "12345678910", "0123456789", "987654321", "87654321",
        "11111111", "22222222", "33333333", "44444444", "55555555", "66666666", "77777777", "88888888", "99999999", "00000000",
        "11223344", "12341234", "12121212", "13579246", "1q2w3e4r", "1q2w3e4r5t", "1qaz2wsx", "q1w2e3r4", "qwertyui", "qwertyuiop",
        "qwerty123", "qwerty12", "qwer1234", "asdfghjk", "asdfghjkl", "asdf1234", "zxcvbnm1", "zxcvbnm123", "abcd1234", "abc12345",
        "abcdefgh", "abcd@1234", "password", "password1", "password12", "password123", "passw0rd", "p@ssw0rd", "p@ssword", "pass1234",
        "senha123", "senha1234", "senha12345", "senhasenha", "minhasenha", "minhasenha123", "senha@123", "senha#123", "senhaforte",
        "mudar123", "mudar@123", "trocar123", "teste123", "teste1234", "testando", "testando123", "admin123", "admin1234", "administrador",
        "adminadmin", "root1234", "letmein1", "welcome1", "welcome123", "iloveyou", "iloveyou1", "sunshine", "princess", "football",
        "baseball", "superman", "trustno1", "dragon12", "monkey12", "master12", "shadow12", "michael1", "charlie1", "jordan23",
        "brasil123", "brasil2020", "brasil2024", "brasil2025", "brasil2026", "brasileiro", "flamengo", "flamengo1", "corinthians",
        "palmeiras", "santos123", "gremio123", "cruzeiro", "saopaulo", "vasco1898", "botafogo", "fluminense", "internacional",
        "amor1234", "meuamor1", "euteamo1", "te amo123", "teamo123", "deus1234", "deusefiel", "jesus123", "mudarsenha", "motorista",
        "motorista1", "motorista123", "transporte", "transporte1", "escolar123", "escola123", "escola1234", "aluno1234", "responsavel",
        "ajudante1", "ajudante123", "vanescolar", "viagens123", "school123", "schooltransport", "transport1", "bemvindo1", "bemvindo123",
        "bemvindo", "bomdia123", "felicidade", "123mudar", "123456a", "123456aa", "123456ab", "1234abcd", "a1b2c3d4", "aa123456",
        "qazwsxedc", "qweasdzxc", "qweasd123", "1234qwer", "147258369", "159753456", "741852963", "963852741", "456789123", "321654987",
        "654321654", "123123123", "112233445", "121212121", "101010101", "1234512345", "9876543210", "abc123456", "abcabcabc", "teste@123"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static bool EhComum(string senha) => Lista.Contains(senha);
}
