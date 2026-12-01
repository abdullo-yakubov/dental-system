namespace DentalLocal.Infrastructure.Security;

/// <summary>
/// Источник ключевого материала для секретов, которые не должны жить в БД в открытом/обратимом виде:
/// автобэкапы и подпись bearer-токенов (см. п. A1.4 аудита безопасности — HMAC-секрет раньше лежал в
/// app_settings, т.е. компрометация дампа БД давала возможность подделывать токены). Секрет
/// генерируется один раз и хранится на диске зашифрованным через DPAPI (машинный секрет), а не как
/// строка в БД или исходном коде.
/// </summary>
public interface IMachineSecretProvider
{
    byte[] GetOrCreateAutoBackupSecret();

    byte[] GetOrCreateAuthTokenSecret();

    /// <summary>Одноразовая миграция: сохраняет секрет, ранее хранившийся в БД, под DPAPI — только
    /// если файла секрета ещё нет (не перезаписывает уже мигрированный/сгенерированный секрет).</summary>
    void ImportAuthTokenSecretIfMissing(byte[] secret);
}
