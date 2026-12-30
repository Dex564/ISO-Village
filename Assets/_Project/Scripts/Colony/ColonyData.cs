using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Всё, что колония запоминает между запусками. Лежит внутри SaveData.</summary>
[Serializable]
public class ColonyData
{
    public int day;             // 0 — колония ещё не начиналась (новый мир или старое сохранение)
    public float dayProgress;   // 0..1, где мы внутри суток

    public int hungryDays;      // сколько дней подряд не хватало еды
    public bool cold;           // прошлой зимней ночью не хватило дров

    public float buffMultiplier = 1f;   // временный эффект события (1 = нет эффекта)
    public int buffDaysLeft;

    public int goalIndex;           // номер текущей цели
    public string pendingEventId;   // событие, на которое игрок ещё не ответил
    public string lastEventId;      // чтобы одно и то же не выпадало дважды подряд

    public List<Vector2Int> marked = new List<Vector2Int>();    // клетки, помеченные для добычи
    public string lastDawn;         // сводка последнего рассвета для верхней панели
}
