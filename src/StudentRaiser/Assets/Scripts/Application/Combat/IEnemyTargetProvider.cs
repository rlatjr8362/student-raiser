using System.Collections.Generic;
using UnityEngine;

namespace StudentRaiser
{
    public interface IEnemyTargetProvider
    {
        void CollectTargets(Vector3 origin, float range, int maximum, List<EnemyHealth> results);
    }
}
