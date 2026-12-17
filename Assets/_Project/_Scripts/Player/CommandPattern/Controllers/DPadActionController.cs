using Smash.Player.CommandPattern.ActionCommands;
using Smash.StructsAndEnums;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Smash.Player.CommandPattern.Controllers
{
	public class DPadActionController : ActionController
	{
		private float m_horizontalInput;
		private float m_verticalInput;
		private DPadDirection m_currentDPadHorizontalDirection;
		private DPadDirection m_currentDPadVerticalDirection;
		private readonly MoveActionCommand m_moveCommand = new();
		
		protected override void SetupActions()
		{
			m_currentDPadHorizontalDirection = DPadDirection.None;
			m_currentDPadVerticalDirection = DPadDirection.None;
			
			_inputActionsController.Horizontal += HandleHorizontal;
			_inputActionsController.Vertical += HandleVertical;
			_inputActionsController.Move += HandleMove;
		}
		
		protected override void RemoveActions()
		{
			_inputActionsController.Horizontal -= HandleHorizontal;
			_inputActionsController.Vertical -= HandleVertical;
			_inputActionsController.Move -= HandleMove;
		}

		private void HandleMove(Vector2 value)
		{
			m_moveCommand.Value = value;
			AddToSequence(m_moveCommand);
		}

		private void HandleHorizontal(InputAction.CallbackContext ctx)
		{
			m_horizontalInput = ctx.ReadValue<float>();
			m_currentDPadHorizontalDirection = m_horizontalInput switch
			{
				> 0.5f => DPadDirection.Right,
				< -0.5f => DPadDirection.Left,
				_ => DPadDirection.None
			};
			CreateDpadCommand(m_currentDPadHorizontalDirection, out IGameplayActionCommand command);
			AddToSequence(command);
		}

		private void HandleVertical(InputAction.CallbackContext ctx)
		{
			m_verticalInput = ctx.ReadValue<float>();
			m_currentDPadVerticalDirection = m_verticalInput switch
			{
				> 0.5f => DPadDirection.Up,
				< -0.5f => DPadDirection.Down,
				_ => DPadDirection.None
			};
			CreateDpadCommand(m_currentDPadVerticalDirection, out IGameplayActionCommand command);
			AddToSequence(command);
		}

		private static void CreateDpadCommand(in DPadDirection direction, out IGameplayActionCommand command)
		{
			command = direction switch
			{
				DPadDirection.Up => new DPadUpActionCommand(),
				DPadDirection.Down => new DPadDownActionCommand(),
				DPadDirection.Left => new DPadLeftActionCommand(),
				DPadDirection.Right => new DPadRightActionCommand(),
				_ => new DPadNullActionCommand()
			};
		}
	}
}
