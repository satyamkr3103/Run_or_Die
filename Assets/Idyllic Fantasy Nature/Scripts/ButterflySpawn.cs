using UnityEngine;

namespace IdyllicFantasyNature
{
    public class ButterflySpawn : MonoBehaviour
    {
        [Tooltip("child with the mesh renderer to make the butterfly invisible when the animation is not running")]
        [SerializeField] private GameObject _butterflyChild;
        
        private ButterflySpawnArea _area;
        
        private float _cooldown = 0;
        
        private bool _isPlaying = false;
        
        private Animator _animator;

        
        void Start()
        {
            _animator = GetComponent<Animator>();
            _area = GetComponentInParent<ButterflySpawnArea>();

            
            _animator.enabled = false;

            
            _cooldown = Random.Range(_area.MinCooldown, _area.MaxCooldown);

            
            _butterflyChild.SetActive(false);
        }

        
        void Update()
        {
            ActivateButterfly();
        }


        
        
        
        private void ActivateButterfly()
        {
            if (!_isPlaying)
            {
                if (_cooldown <= 0)
                {
                    
                    _animator.enabled = true;
                    
                    _cooldown = Random.Range(_area.MinCooldown, _area.MaxCooldown);
                    
                    _butterflyChild.SetActive(true);
                    
                    transform.position = new Vector3(Random.Range(_area.Collider.bounds.min.x, _area.Collider.bounds.max.x), Random.Range(_area.Collider.bounds.min.y, _area.Collider.bounds.max.y), Random.Range(_area.Collider.bounds.min.z, _area.Collider.bounds.max.z));

                    _isPlaying = true;

                }
                else
                {
                    _cooldown -= Time.deltaTime;
                }
            }
        }

        
        
        
        
        public void AnimationEnded()
        {
            _isPlaying = false;
            _animator.enabled = false;
            _butterflyChild.SetActive(false);
        }
    }
}
